using Crm.Application.Common;
using Crm.Application.Common.Files;
using Crm.Application.Common.Paging;
using Crm.Application.Quotes;

namespace Crm.UnitTests.Application;

// Küçük, saf (yan etkisiz) yardımcılar: en ucuz ve en hızlı testler. Test piramidinin tabanı.
public class SmallPartsTests
{
    [Fact]
    public void KeysetCursor_RoundTrips()
    {
        var cursor = new KeysetCursor(new DateTime(2027, 1, 15, 10, 0, 0, DateTimeKind.Utc), 12345);

        Assert.True(KeysetCursor.TryDecode(cursor.Encode(), out var decoded));
        Assert.Equal(cursor, decoded);
    }

    [Theory]
    [InlineData("")]
    [InlineData("bozuk!!")]
    [InlineData("MTIz")]          // base64 ama "ticks:id" değil
    public void KeysetCursor_RejectsGarbage(string value) => Assert.False(KeysetCursor.TryDecode(value, out _));

    [Theory]
    [InlineData("Yazılım", "%yazılım%")]
    [InlineData("50%", "%50\\%%")]          // Kullanıcının % ve _ karakterleri joker değil, harf olarak aranır
    [InlineData("a_b", "%a\\_b%")]
    public void SearchPattern_EscapesWildcards(string term, string expected) => Assert.Equal(expected, SearchPattern.Contains(term));

    [Theory]
    [InlineData("%PDF-1.7 ...", ".pdf", true)]
    [InlineData("MZ\u0090 exe", ".pdf", false)]
    [InlineData("PK\u0003\u0004....", ".xlsx", true)]
    public void FileTypes_ChecksSignature(string header, string extension, bool expected)
    {
        var bytes = header.Select(c => (byte)c).ToArray();
        Assert.Equal(expected, FileTypes.Matches(FileTypes.Attachments[extension], bytes));
    }

    [Theory]
    [InlineData("../../etc/passwd.pdf", ".pdf", "passwd.pdf")]
    [InlineData("C:\\Users\\x\\Sözleşme 2027.PDF", ".pdf", "Sözleşme 2027.pdf")]
    [InlineData("a<b>:c|d?.pdf", ".pdf", "abcd.pdf")]
    [InlineData("....pdf", ".pdf", "dosya.pdf")]
    public void FileTypes_SafeFileName(string input, string extension, string expected) =>
        Assert.Equal(expected, FileTypes.SafeFileName(input, extension));

    [Fact]
    public void CreateQuoteValidator_RequiresDescriptionAndPriceForCustomLines()
    {
        var validator = new CreateQuoteRequestValidator();
        var request = new CreateQuoteRequest(1, null, null, null,
            [new QuoteItemRequest(ProductId: null, Description: null, Quantity: 0, UnitPrice: null, VatRate: 120, DiscountRate: -1)]);

        var result = validator.Validate(request);

        Assert.Equivalent(
            new[] { "Items[0].Description", "Items[0].Quantity", "Items[0].UnitPrice", "Items[0].VatRate", "Items[0].DiscountRate" },
            result.Errors.Select(e => e.PropertyName).Distinct().ToArray());
    }
}
