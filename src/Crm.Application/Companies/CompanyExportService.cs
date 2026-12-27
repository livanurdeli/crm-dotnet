using Crm.Application.Common.Abstractions;
using Crm.Application.Common.Results;
using Crm.Application.Common.Security;
using Crm.Application.Common.Spreadsheets;
using Crm.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Companies;

public interface ICompanyExportService
{
    Task<Result<(string FileName, byte[] Content)>> ExportAsync(CompanyListQuery query, CancellationToken ct);
}

// Firma listesini, ekrandaki filtre ve sıralamayla AYNEN Excel'e aktarır (sayfalama hariç: tüm sonuçlar).
public sealed class CompanyExportService(
    IAppDbContext db, IAccessScopeProvider scopes, IUserDirectory users, ISpreadsheet spreadsheet, TimeProvider clock)
    : ICompanyExportService
{
    // Senkron (istek içinde) üretim için üst sınır: 50.000 satır ~3-4 sn ve birkaç MB. Daha büyüğü arka plan işi olmalı
    // (içe aktarmadaki gibi: kuyruğa al, bitince bildir, dosyayı indir). Kullanıcıdan filtreyi daraltmasını istiyoruz.
    public const int MaxRows = 50_000;

    private static readonly SpreadsheetColumn[] Columns =
    [
        new("Id"), new("Firma Adı"), new("Sektör"), new("Vergi No"), new("Telefon"), new("Adres"),
        new("Sahip"), new("Kişi Sayısı", "0"), new("Açık Fırsat", "0"), new("Oluşturulma", "dd.mm.yyyy hh:mm")
    ];

    public async Task<Result<(string FileName, byte[] Content)>> ExportAsync(CompanyListQuery query, CancellationToken ct)
    {
        var scope = await scopes.GetAsync(ct);
        var all = scope.All;
        var ownerIds = scope.OwnerIds;
        var companies = CompanyListFilters.ApplySort(
            CompanyListFilters.Apply(db.Companies.AsNoTracking().VisibleTo(scope), query), query.Sort);

        // MaxRows + 1 iste: fazlası geldiyse sınır aşılmış demektir (ayrı COUNT sorgusu gerekmez)
        var rows = await companies.Take(MaxRows + 1)
            .Select(c => new
            {
                c.Id, c.Name, c.Industry, c.TaxNumber, c.Phone, c.Address, c.OwnerId, c.CreatedAt,
                Contacts = c.Contacts.Count(),
                OpenDeals = c.Deals.Count(d => d.Stage != DealStage.Won && d.Stage != DealStage.Lost && (all || ownerIds.Contains(d.OwnerId)))
            })
            .ToListAsync(ct);
        if (rows.Count > MaxRows)
            return Error.BusinessRule($"Sonuç {MaxRows:N0} satırdan fazla; filtreleri daraltın (ör. sektör, sahip, tarih aralığı).");

        var names = await users.GetDisplayNamesAsync(rows.Select(r => r.OwnerId).Distinct().ToArray(), ct);
        var istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        var content = spreadsheet.Write("Firmalar", Columns, rows.Select(r => new object?[]
        {
            r.Id, r.Name, r.Industry, r.TaxNumber, r.Phone, r.Address,
            names.GetValueOrDefault(r.OwnerId, $"#{r.OwnerId}"), r.Contacts, r.OpenDeals,
            TimeZoneInfo.ConvertTimeFromUtc(r.CreatedAt, istanbul)     // Excel'de saat dilimi yok: kullanıcının yerel saati
        }));

        var stamp = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), istanbul).ToString("yyyyMMdd-HHmm");
        return ($"firmalar-{stamp}.xlsx", content);
    }
}
