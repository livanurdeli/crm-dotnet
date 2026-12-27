using FluentValidation;

namespace Crm.Application.Common.Paging;

// Liste sorgularının ortak parametreleri: ?page=2&pageSize=20&sort=-createdAt
// Sınıf (record değil) + init property: [FromQuery] ile bağlanırken gönderilmeyen alanlar varsayılan değerini alır.
public abstract class PageQuery
{
    public const int MaxPageSize = 100;

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;

    // Sıralama alanı; başında "-" varsa azalan. Ör. "name", "-createdAt". Geçerli alanlar her listenin kendi validator'ında.
    public string? Sort { get; init; }

    internal int Skip => (Page - 1) * PageSize;
}

// Keyset pagination parametreleri: ?cursor=...&pageSize=50 (sayfa numarası yok)
public abstract class CursorQuery
{
    public string? Cursor { get; init; }
    public int PageSize { get; init; } = 50;
}

public static class PageQueryRules
{
    // Sayfa ve sayfa boyutu kuralları. Üst sınır şart: ?pageSize=1000000 tek istekte bütün tabloyu çekmesin.
    public static void AddPagingRules<T>(this AbstractValidator<T> validator, string[] sortFields) where T : PageQuery
    {
        validator.RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        validator.RuleFor(x => x.PageSize).InclusiveBetween(1, PageQuery.MaxPageSize);
        validator.RuleFor(x => x.Sort)
            .Must(s => s is null || sortFields.Contains(s.TrimStart('-'), StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Sıralama alanı şunlardan biri olmalı: {string.Join(", ", sortFields)} (azalan için başına '-').");
    }

    public static void AddCursorRules<T>(this AbstractValidator<T> validator) where T : CursorQuery
    {
        validator.RuleFor(x => x.PageSize).InclusiveBetween(1, PageQuery.MaxPageSize);
        validator.RuleFor(x => x.Cursor)
            .Must(c => c is null || KeysetCursor.TryDecode(c, out _))
            .WithMessage("İmleç (cursor) geçersiz; bir önceki yanıttaki nextCursor değerini olduğu gibi gönderin.");
    }

    // "-createdAt" → ("createdat", true)
    public static (string Field, bool Descending) ParseSort(string? sort, string defaultField, bool defaultDescending = false)
    {
        if (string.IsNullOrWhiteSpace(sort))
            return (defaultField.ToLowerInvariant(), defaultDescending);
        var descending = sort.StartsWith('-');
        return (sort.TrimStart('-').ToLowerInvariant(), descending);
    }
}
