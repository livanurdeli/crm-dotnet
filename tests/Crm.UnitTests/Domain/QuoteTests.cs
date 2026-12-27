using Crm.Domain.Common;
using Crm.Domain.Entities;
using Crm.Domain.Enums;
using Crm.Domain.Events;

namespace Crm.UnitTests.Domain;

public class QuoteTests
{
    private static readonly DateOnly Today = new(2027, 1, 15);
    private static readonly DateTime Now = new(2027, 1, 15, 10, 0, 0, DateTimeKind.Utc);

    private static QuoteItem Item(decimal qty, decimal price, decimal discount = 0, decimal vat = 20) =>
        new() { Description = "Kalem", Quantity = qty, UnitPrice = price, DiscountRate = discount, VatRate = vat };

    private static Quote NewQuote(params QuoteItem[] items) =>
        Quote.Create("TKL-2027-0001", dealId: 1, contactId: null, "TRY", Today, Today.AddDays(30), null, items);

    [Theory]
    [InlineData(2.345, 2.35)]       // AwayFromZero: .5 yukarı (banker's rounding 2,34 verirdi)
    [InlineData(2.335, 2.34)]       // Banker's rounding burada da 2,34 verir; farkı yukarıdaki satır gösterir
    [InlineData(-2.345, -2.35)]
    [InlineData(10.004, 10.00)]
    public void Money_Round_UsesAwayFromZero(decimal value, decimal expected) =>
        Assert.Equal(expected, Money.Round(value));

    [Fact]
    public void Calculate_LineWithDiscountAndVat()
    {
        // 10 × 7.273,35 = 72.733,50 → %12,5 iskonto = 9.091,6875 → 9.091,69 → net 63.641,81 → %20 KDV = 12.728,362 → 12.728,36
        var item = Item(10, 7273.35m, discount: 12.5m);

        item.Calculate();

        Assert.Equal(72_733.50m, item.LineGross);
        Assert.Equal(9_091.69m, item.LineDiscount);
        Assert.Equal(63_641.81m, item.LineNet);
        Assert.Equal(12_728.36m, item.LineVat);
        Assert.Equal(76_370.17m, item.LineTotal);
    }

    [Fact]
    public void Calculate_FractionalQuantity()
    {
        var item = Item(2.5m, 12_656.16m, discount: 5, vat: 10);   // 31.640,40 − 1.582,02 = 30.058,38; KDV 3.005,84

        item.Calculate();

        Assert.Equal(30_058.38m, item.LineNet);
        Assert.Equal(3_005.84m, item.LineVat);
    }

    [Fact]
    public void Totals_AreSumsOfRoundedLines_AndGroupedByVatRate()
    {
        var quote = NewQuote(Item(10, 7273.35m, 12.5m, 20), Item(1, 49_504.17m, 0, 0), Item(2.5m, 12_656.16m, 5, 10), Item(3, 1999.99m, 0, 20));

        Assert.Equal(159_878.04m, quote.Subtotal);
        Assert.Equal(10_673.71m, quote.DiscountTotal);
        Assert.Equal(149_204.33m, quote.NetTotal);
        Assert.Equal(16_934.19m, quote.VatTotal);
        Assert.Equal(166_138.52m, quote.GrandTotal);
        Assert.Equal(quote.Items.Sum(i => i.LineTotal), quote.GrandTotal);     // Satırları elle toplayan aynı sonucu bulur

        Assert.Equal(
            [(0m, 49_504.17m, 0m), (10m, 30_058.38m, 3_005.84m), (20m, 69_641.78m, 13_928.35m)],
            quote.VatBreakdown());
        Assert.Equal([1, 2, 3, 4], quote.Items.Select(i => i.LineNo));
    }

    [Fact]
    public void Update_ReplacesItemsAndRecalculates_OnlyWhenDraft()
    {
        var quote = NewQuote(Item(1, 100));

        Assert.Null(quote.Update(null, Today.AddDays(10), "not", [Item(2, 50), Item(1, 10, vat: 0)]));
        Assert.Equal(110m, quote.NetTotal);
        Assert.Equal(20m, quote.VatTotal);

        quote.MarkSent(Now);
        Assert.NotNull(quote.Update(null, Today, null, [Item(1, 1)]));
        Assert.Equal(110m, quote.NetTotal);         // Gönderilmiş teklif değişmedi
    }

    [Fact]
    public void Accept_DraftQuote_IsNotAllowed()
    {
        var quote = NewQuote(Item(1, 100));

        Assert.NotNull(quote.Accept(acceptedById: 5, Today, Now));
        Assert.Equal(QuoteStatus.Draft, quote.Status);
    }

    [Fact]
    public void Accept_SentQuote_RaisesEventWithNetTotal()
    {
        var quote = NewQuote(Item(3, 100, discount: 10));      // Net 270, KDV 54
        quote.MarkSent(Now);

        Assert.Null(quote.Accept(acceptedById: 5, Today, Now));

        Assert.Equal(QuoteStatus.Accepted, quote.Status);
        var e = Assert.IsType<QuoteAcceptedEvent>(Assert.Single(quote.GetDomainEvents()));
        Assert.Equal(270m, e.NetTotal);                         // Fırsatın tutarı KDV hariç olur
        Assert.Equal(5, e.AcceptedById);
    }

    [Fact]
    public void Accept_AfterValidUntil_IsNotAllowed()
    {
        var quote = NewQuote(Item(1, 100));
        quote.MarkSent(Now);

        Assert.NotNull(quote.Accept(5, Today.AddDays(31), Now));
        Assert.Null(quote.Accept(5, Today.AddDays(30), Now));   // Son gün dahil
    }

    [Fact]
    public void Reject_OnlySent_AndCannotAcceptAfterwards()
    {
        var quote = NewQuote(Item(1, 100));
        Assert.NotNull(quote.Reject("x", Now));

        quote.MarkSent(Now);
        Assert.Null(quote.Reject("  Bütçe yok ", Now));
        Assert.Equal("Bütçe yok", quote.RejectionReason);
        Assert.NotNull(quote.Accept(5, Today, Now));
        Assert.NotNull(quote.MarkSent(Now));
    }
}
