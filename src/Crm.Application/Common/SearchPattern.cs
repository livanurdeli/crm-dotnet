namespace Crm.Application.Common;

// Kullanıcının arama metnini güvenli bir LIKE desenine çevirir.
// "%" ve "_" LIKE'ta joker karakterdir: kullanıcı "50%" ararsa "50 ile başlayan her şey" anlamına gelmesin diye kaçışlanır.
// Küçük harfe çevirip lower(kolon) ile karşılaştırıyoruz: büyük/küçük harf duyarsız arama + lower(name) üzerindeki
// trigram index'i kullanılabilsin (bkz. CompanyConfiguration ve AddListIndexes migration'ı).
public static class SearchPattern
{
    public const string EscapeChar = "\\";

    public static string Contains(string term) => $"%{Escape(term.Trim().ToLowerInvariant())}%";

    public static string StartsWith(string term) => $"{Escape(term.Trim().ToLowerInvariant())}%";

    private static string Escape(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
