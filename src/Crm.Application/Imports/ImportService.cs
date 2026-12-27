using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Files;
using Crm.Application.Common.Jobs;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Crm.Application.Common.Spreadsheets;
using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Imports;

public interface IImportService
{
    Task<Result<ImportJobResponse>> StartCompanyImportAsync(Stream file, string? fileName, bool dryRun, CancellationToken ct);
    Task<Result<ImportJobResponse>> GetAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<ImportJobResponse>> GetMineAsync(CancellationToken ct);
    byte[] GetCompanyTemplate();
    Task<Result<byte[]>> GetErrorReportAsync(int id, CancellationToken ct);
}

// İçe aktarmanın HTTP tarafı: dosyayı doğrula, depola, iş kaydı aç, kuyruğa at, hemen dön (202 Accepted).
// Asıl iş CompanyImportJob'da: 10.000 satırı istek içinde işlemek isteği dakikalarca açık tutar, zaman aşımına uğrar,
// kullanıcı sayfayı kapatırsa yarıda kalır. Arka planda: kalıcı, yeniden denenebilir, bitince bildirim.
public sealed class ImportService(
    IAppDbContext db, ICurrentUser currentUser, IFileStorage storage, IBackgroundJobs jobs,
    ISpreadsheet spreadsheet, TimeProvider clock) : IImportService
{
    public const long MaxFileBytes = 10 * 1024 * 1024;

    public async Task<Result<ImportJobResponse>> StartCompanyImportAsync(Stream file, string? fileName, bool dryRun, CancellationToken ct)
    {
        // Uzantı yetmez: içerik gerçekten zip (xlsx) mi? Eski .xls (binary) ve CSV desteklenmiyor, açıkça söylüyoruz.
        if (!string.Equals(Path.GetExtension(fileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
            return Error.BusinessRule("Sadece .xlsx dosyası yüklenebilir (Excel 2007+). Eski .xls için dosyayı .xlsx olarak kaydedin.");
        var header = new byte[FileTypes.SignatureBytes];
        var read = await file.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
        if (!FileTypes.Matches(FileTypes.Xlsx, header.AsSpan(0, read)))
            return Error.BusinessRule("Dosya içeriği geçerli bir Excel (.xlsx) dosyası değil.");
        file.Position = 0;

        var key = await storage.SaveAsync(file, ".xlsx", ct);
        var job = new ImportJob
        {
            Kind = "companies",
            FileName = FileTypes.SafeFileName(fileName, ".xlsx"),
            StorageKey = key,
            DryRun = dryRun,
            CreatedById = currentUser.Id,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };
        db.ImportJobs.Add(job);
        await db.SaveChangesAsync(ct);

        // Kayıt veritabanında OLDUKTAN sonra kuyruğa: iş başladığında kaydı bulabilsin. (Kuyruğa atmadan çökersek kayıt
        // "Queued" kalır; ileride bir temizlik işi bunları yeniden kuyruğa atabilir. Outbox ile de çözülebilirdi.)
        jobs.Enqueue<CompanyImportJob>(j => j.RunAsync(job.Id, CancellationToken.None));
        return ImportJobResponse.From(job);
    }

    public async Task<Result<ImportJobResponse>> GetAsync(int id, CancellationToken ct)
    {
        var job = await FindMineAsync(id, ct);
        return job is null ? Error.NotFound("İçe aktarma", id) : ImportJobResponse.From(job);
    }

    public async Task<IReadOnlyList<ImportJobResponse>> GetMineAsync(CancellationToken ct)
    {
        var userId = currentUser.Id;
        var list = await db.ImportJobs.AsNoTracking().Where(j => j.CreatedById == userId)
            .OrderByDescending(j => j.Id).Take(20).ToListAsync(ct);
        return list.Select(j => ImportJobResponse.From(j, maxErrors: 0)).ToList();
    }

    // Boş şablon: doğru başlıklar + bir örnek satır. Kullanıcı sütun adlarını tahmin etmek zorunda kalmaz.
    public byte[] GetCompanyTemplate() => spreadsheet.Write("Firmalar",
        CompanyImportColumns.All.Select(h => new SpreadsheetColumn(h == CompanyImportColumns.Name ? h + " *" : h)).ToList(),
        [["Örnek Lojistik A.Ş.", "Lojistik", "1234567890", "+90 212 555 00 00", "İstanbul", "Ayşe", "Yılmaz", "Satın Alma Müdürü", "ayse@ornek.com", ""]]);

    // Hatalı satırlar Excel olarak: kullanıcı düzeltip sadece onları tekrar yükleyebilir
    public async Task<Result<byte[]>> GetErrorReportAsync(int id, CancellationToken ct)
    {
        var job = await FindMineAsync(id, ct);
        if (job is null)
            return Error.NotFound("İçe aktarma", id);
        return spreadsheet.Write("Hatalar", [new("Satır", "0"), new("Sütun"), new("Hata")],
            job.Errors.Select(e => new object?[] { e.Row, e.Column, e.Message }));
    }

    // Başkasının işi için 404 (varlığını söyleme). Admin de sadece kendininkini görür: dosyada kişisel veri olabilir.
    private Task<ImportJob?> FindMineAsync(int id, CancellationToken ct)
    {
        var userId = currentUser.Id;
        return db.ImportJobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id && j.CreatedById == userId, ct);
    }
}
