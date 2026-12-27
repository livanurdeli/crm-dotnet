using Crm.Application.Common.Paging;
using FluentValidation;

namespace Crm.Application.Companies;

// GET /api/companies?search=yazılım&industry=Lojistik&ownerId=3&createdFrom=2026-01-01&sort=-createdAt&page=2&pageSize=20
// Tüm parametreler opsiyonel; verilmeyen filtre uygulanmaz (IQueryable'a koşul koşul eklenir → dinamik sorgu).
public sealed class CompanyListQuery : PageQuery
{
    public static readonly string[] SortFields = ["name", "createdAt", "industry"];

    public string? Search { get; init; }        // Firma adında geçen metin veya vergi no başlangıcı
    public string? Industry { get; init; }      // Sektör (tam eşleşme)
    public int? OwnerId { get; init; }
    public DateOnly? CreatedFrom { get; init; }  // Dahil
    public DateOnly? CreatedTo { get; init; }    // Dahil (o günün sonuna kadar)
}

// Keyset sürümü: GET /api/companies/feed?search=...&cursor=...  — sıralama sabit: en yeni önce (created_at, id)
public sealed class CompanyFeedQuery : CursorQuery
{
    public string? Search { get; init; }
    public string? Industry { get; init; }
}

public class CompanyListQueryValidator : AbstractValidator<CompanyListQuery>
{
    public CompanyListQueryValidator()
    {
        this.AddPagingRules(CompanyListQuery.SortFields);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Industry).MaximumLength(100);
        RuleFor(x => x.OwnerId).GreaterThan(0).When(x => x.OwnerId is not null);
        RuleFor(x => x.CreatedTo).GreaterThanOrEqualTo(x => x.CreatedFrom)
            .When(x => x.CreatedFrom is not null && x.CreatedTo is not null)
            .WithMessage("Bitiş tarihi başlangıçtan önce olamaz.");
    }
}

public class CompanyFeedQueryValidator : AbstractValidator<CompanyFeedQuery>
{
    public CompanyFeedQueryValidator()
    {
        this.AddCursorRules();
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Industry).MaximumLength(100);
    }
}
