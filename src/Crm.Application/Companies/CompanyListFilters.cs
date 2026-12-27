using Crm.Application.Common;
using Crm.Application.Common.Paging;
using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Companies;

// Firma listesi filtreleri ve sıralaması. Ekrandaki liste (GET /api/companies) ile Excel'e aktarma
// (GET /api/companies/export) AYNI kuralları kullanır: kullanıcı ekranda ne görüyorsa dosyaya o iner.
internal static class CompanyListFilters
{
    public static IQueryable<Company> Apply(IQueryable<Company> companies, CompanyListQuery query)
    {
        companies = Filter(companies, query.Search, query.Industry);
        if (query.OwnerId is { } ownerId)
            companies = companies.Where(c => c.OwnerId == ownerId);
        if (query.CreatedFrom is { } from)
        {
            var fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            companies = companies.Where(c => c.CreatedAt >= fromUtc);
        }
        if (query.CreatedTo is { } to)
        {
            var toExclusive = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);  // O günün tamamı dahil
            companies = companies.Where(c => c.CreatedAt < toExclusive);
        }
        return companies;
    }

    public static IQueryable<Company> ApplySort(IQueryable<Company> companies, string? sort)
    {
        // Sıralama: her zaman Id ile de sırala (tie-breaker). Aynı ada sahip iki firma varsa sıraları sayfadan sayfaya
        // değişmesin; yoksa bir kayıt iki sayfada birden görünüp diğeri hiç görünmeyebilir.
        var (field, descending) = PageQueryRules.ParseSort(sort, "name");
        return (field, descending) switch
        {
            ("createdat", false) => companies.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id),
            ("createdat", true) => companies.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id),
            ("industry", false) => companies.OrderBy(c => c.Industry).ThenBy(c => c.Name).ThenBy(c => c.Id),
            ("industry", true) => companies.OrderByDescending(c => c.Industry).ThenBy(c => c.Name).ThenBy(c => c.Id),
            (_, true) => companies.OrderByDescending(c => c.Name).ThenByDescending(c => c.Id),
            _ => companies.OrderBy(c => c.Name).ThenBy(c => c.Id)
        };
    }

    // Arama ve sektör filtresi: liste ve feed ortak kullanır.
    public static IQueryable<Company> Filter(IQueryable<Company> companies, string? search, string? industry)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var pattern = SearchPattern.Contains(term);
            // SQL: lower(c.name) LIKE '%yazılım%' ESCAPE '\' → lower(name) üzerindeki trigram (GIN) index'ini kullanır.
            // Rakamlardan oluşan aramada vergi numarasının başına da bakılır (B-tree index, "LIKE '123%'").
            if (term.All(char.IsAsciiDigit))
            {
                var prefix = SearchPattern.StartsWith(term);
                companies = companies.Where(c => EF.Functions.Like(c.Name.ToLower(), pattern, SearchPattern.EscapeChar)
                                                 || EF.Functions.Like(c.TaxNumber!, prefix, SearchPattern.EscapeChar));
            }
            else
            {
                companies = companies.Where(c => EF.Functions.Like(c.Name.ToLower(), pattern, SearchPattern.EscapeChar));
            }
        }
        if (!string.IsNullOrWhiteSpace(industry))
        {
            var value = industry.Trim();
            companies = companies.Where(c => c.Industry == value);
        }
        return companies;
    }
}
