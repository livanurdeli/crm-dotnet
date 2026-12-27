namespace Crm.Application.Common;

public static class StringExtensions
{
    // "  " veya "" gelirse null döner, değilse baştaki/sondaki boşlukları siler.
    // Böylece "bilinmiyor" veritabanında tek bir şekilde (NULL) temsil edilir. Tüm servisler bunu kullanır.
    public static string? NullIfWhiteSpace(this string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
