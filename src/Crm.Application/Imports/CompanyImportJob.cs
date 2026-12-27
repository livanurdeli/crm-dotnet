using System.Diagnostics;
using Crm.Application.Common;
using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Files;
using Crm.Application.Common.Spreadsheets;
using Crm.Application.Companies;
using Crm.Application.Notifications;
using Crm.Domain.Entities;
using Crm.Domain.Enums;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using C = Crm.Application.Imports.CompanyImportColumns;

namespace Crm.Application.Imports;

// Excel'den firma (+ isteğe bağlı birer kişi) içe aktarma. Hangfire çalıştırır (ImportService kuyruğa atar).
//
// Kurallar:
//   - Satır satır doğrulama; hatalı satır atlanır ve raporlanır, geçerli satırlar eklenir ("kısmi başarı").
//   - Firma kuralları elle YAZILMADI: CreateCompanyRequestValidator kullanılır → API ile Excel aynı kuralları uygular.
//   - Vergi no: hem veritabanındakilerle hem dosyanın içindeki diğer satırlarla çakışma kontrolü (tek sorguda).
//   - Tüm eklemeler TEK transaction'da: iş yarıda çökerse hiçbir şey eklenmez; Hangfire yeniden denediğinde çift kayıt olmaz.
//   - 1.000'lik partiler: AddRange + SaveChanges + ChangeTracker.Clear → bellek ve change tracker şişmez.
public sealed class CompanyImportJob(
    IAppDbContext db,
    IFileStorage storage,
    ISpreadsheet spreadsheet,
    IValidator<CreateCompanyRequest> companyValidator,
    INotificationService notifications,
    TimeProvider clock,
    ILogger<CompanyImportJob> logger)
{
    public const int MaxRows = 10_000;
    private const int BatchSize = 1_000;

    public async Task RunAsync(int importId, CancellationToken ct)
    {
        var job = await db.ImportJobs.FirstOrDefaultAsync(j => j.Id == importId, ct);
        if (job is null || job.Status is ImportStatus.Completed or ImportStatus.Failed)
            return;                                         // Silinmiş veya zaten bitmiş (yeniden çalıştırma güvenli)

        job.Status = ImportStatus.Processing;
        job.StartedAt = clock.GetUtcNow().UtcDateTime;
        job.Errors.Clear();
        await db.SaveChangesAsync(ct);                      // Kullanıcı "işleniyor"u görsün (transaction dışında)
        var sw = Stopwatch.StartNew();

        SpreadsheetTable table;
        try
        {
            await using var stream = await storage.OpenReadAsync(job.StorageKey, ct);
            table = spreadsheet.Read(stream, MaxRows);
        }
        catch (SpreadsheetFormatException ex)
        {
            await FailAsync(job, ex.Message, ct);
            return;
        }
        if (!table.HasColumn(C.Name) && !table.HasColumn(C.Name + " *"))
        {
            await FailAsync(job, $"'{C.Name}' sütunu bulunamadı. Şablonu indirip kullanın: GET /api/imports/companies/template", ct);
            return;
        }
        if (table.Truncated)
        {
            await FailAsync(job, $"Dosyada {MaxRows:N0} satırdan fazla veri var; dosyayı bölün.", ct);
            return;
        }

        var valid = await ValidateAsync(job, table, ct);
        job.TotalRows = table.Rows.Count;
        job.FailedRows = table.Rows.Count - valid.Count;

        if (!job.DryRun && valid.Count > 0)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            foreach (var batch in valid.Chunk(BatchSize))
            {
                db.Companies.AddRange(batch);               // Kişiler navigation üzerinden (company.Contacts) birlikte eklenir
                await db.SaveChangesAsync(ct);              // Npgsql INSERT'leri tek round-trip'te gruplar (batching)
                db.ChangeTracker.Clear();                   // Eklenenleri takipten çıkar: sonraki parti hızlı kalsın
            }
            db.ImportJobs.Attach(job);                      // Clear job'u da takipten çıkardı; geri bağla
            Complete(job, valid);
            db.Entry(job).State = EntityState.Modified;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);              // Firmalar ve "Completed" durumu birlikte (ya hep ya hiç)
        }
        else
        {
            Complete(job, valid);
            await db.SaveChangesAsync(ct);
        }
        await storage.DeleteAsync(job.StorageKey, ct);       // Dosyada kişisel veri var: işimiz bitince tutmuyoruz (KVKK)

        logger.LogInformation("İçe aktarma #{Id}: {Ok}/{Total} satır, {Failed} hatalı, {Ms} ms (dryRun: {Dry})",
            job.Id, job.SucceededRows, job.TotalRows, job.FailedRows, sw.ElapsedMilliseconds, job.DryRun);
        var verb = job.DryRun ? "doğrulandı (deneme, kayıt yapılmadı)" : "tamamlandı";
        await notifications.NotifyAsync(job.CreatedById, "ImportCompleted", $"İçe aktarma {verb}",
            $"{job.FileName}: {job.SucceededRows} firma {(job.DryRun ? "geçerli" : "eklendi")}, {job.FailedRows} satır hatalı.",
            $"/imports/{job.Id}", ct);
    }

    private void Complete(ImportJob job, List<Company> valid)
    {
        job.SucceededRows = valid.Count;
        job.CreatedContacts = job.DryRun ? 0 : valid.Sum(c => c.Contacts.Count);
        job.Status = ImportStatus.Completed;
        job.CompletedAt = clock.GetUtcNow().UtcDateTime;
    }

    private async Task<List<Company>> ValidateAsync(ImportJob job, SpreadsheetTable table, CancellationToken ct)
    {
        string? Get(SpreadsheetRow row, string column) => table.Get(row, column) ?? table.Get(row, column + " *");

        // Dosyadaki tüm vergi numaralarından veritabanında olanlar: satır başına sorgu değil, TEK sorgu (= ANY(@p))
        var fileTaxNumbers = table.Rows.Select(r => Get(r, C.TaxNumber)).OfType<string>().Distinct().ToArray();
        var existing = (await db.Companies.Where(c => fileTaxNumbers.Contains(c.TaxNumber!)).Select(c => c.TaxNumber!).ToListAsync(ct))
            .ToHashSet();
        var seenInFile = new Dictionary<string, int>();     // vergi no → ilk göründüğü satır

        var result = new List<Company>();
        foreach (var row in table.Rows)
        {
            var request = new CreateCompanyRequest(Get(row, C.Name) ?? "", Get(row, C.Industry), Get(row, C.TaxNumber),
                                                   Get(row, C.Phone), Get(row, C.Address));
            var rowOk = true;
            void Fail(string column, string message) { job.AddError(row.RowNumber, column, message); rowOk = false; }

            var validation = await companyValidator.ValidateAsync(request, ct);
            foreach (var e in validation.Errors)
                Fail(ColumnFor(e.PropertyName), e.ErrorMessage);

            if (request.TaxNumber is { } tax && validation.IsValid)
            {
                if (existing.Contains(tax))
                    Fail(C.TaxNumber, $"{tax} vergi numaralı firma zaten kayıtlı.");
                else if (seenInFile.TryGetValue(tax, out var firstRow))
                    Fail(C.TaxNumber, $"Aynı vergi numarası dosyada {firstRow}. satırda da var.");
                else
                    seenInFile[tax] = row.RowNumber;
            }

            var contact = BuildContact(row, Get, Fail);
            if (!rowOk)
                continue;

            var company = new Company
            {
                Name = request.Name.Trim(),
                Industry = request.Industry.NullIfWhiteSpace(),
                TaxNumber = request.TaxNumber.NullIfWhiteSpace(),
                Phone = request.Phone.NullIfWhiteSpace(),
                Address = request.Address.NullIfWhiteSpace(),
                OwnerId = job.CreatedById,                  // Yükleyen kişi sahibi olur (API'deki POST ile aynı kural)
                CreatedBy = job.CreatedById                 // Arka planda HTTP kullanıcısı yok; audit için açıkça veriyoruz
            };
            if (contact is not null)
            {
                contact.CreatedBy = job.CreatedById;
                company.Contacts.Add(contact);
            }
            result.Add(company);
        }
        return result;
    }

    private static Contact? BuildContact(SpreadsheetRow row, Func<SpreadsheetRow, string, string?> get, Action<string, string> fail)
    {
        var first = get(row, C.ContactFirstName);
        var last = get(row, C.ContactLastName);
        var email = get(row, C.ContactEmail);
        var title = get(row, C.ContactTitle);
        var phone = get(row, C.ContactPhone);
        if (first is null && last is null && email is null && title is null && phone is null)
            return null;                                    // Kişi sütunları boş: sadece firma

        var ok = true;
        void Check(bool condition, string column, string message) { if (!condition) { fail(column, message); ok = false; } }
        Check(first is not null, C.ContactFirstName, "Kişi bilgisi verildiyse kişi adı zorunlu.");
        Check(last is not null, C.ContactLastName, "Kişi bilgisi verildiyse kişi soyadı zorunlu.");
        Check((first?.Length ?? 0) <= 100 && (last?.Length ?? 0) <= 100 && (title?.Length ?? 0) <= 100, C.ContactFirstName, "Kişi adı/soyadı/unvanı en fazla 100 karakter.");
        Check(email is null || (email.Length <= 200 && System.Net.Mail.MailAddress.TryCreate(email, out _)), C.ContactEmail, "Geçerli bir e-posta adresi değil.");
        Check((phone?.Length ?? 0) <= 30, C.ContactPhone, "Telefon en fazla 30 karakter.");
        return ok ? new Contact { FirstName = first!, LastName = last!, Title = title, Email = email, Phone = phone } : null;
    }

    private static string ColumnFor(string property) => property switch
    {
        nameof(CreateCompanyRequest.Name) => C.Name,
        nameof(CreateCompanyRequest.Industry) => C.Industry,
        nameof(CreateCompanyRequest.TaxNumber) => C.TaxNumber,
        nameof(CreateCompanyRequest.Phone) => C.Phone,
        nameof(CreateCompanyRequest.Address) => C.Address,
        _ => property
    };

    private async Task FailAsync(ImportJob job, string reason, CancellationToken ct)
    {
        job.Status = ImportStatus.Failed;
        job.FailureReason = reason;
        job.CompletedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        await storage.DeleteAsync(job.StorageKey, ct);
        await notifications.NotifyAsync(job.CreatedById, "ImportFailed", "İçe aktarma başarısız", $"{job.FileName}: {reason}",
            $"/imports/{job.Id}", ct);
    }
}
