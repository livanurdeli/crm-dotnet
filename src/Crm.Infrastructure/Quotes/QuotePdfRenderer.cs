using System.Globalization;
using Crm.Application.Quotes;
using Microsoft.Extensions.Options;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Crm.Infrastructure.Quotes;

// Teklifi hazırlayan (bizim) firmanın bilgileri: appsettings "Company" bölümü
public sealed class CompanyInfoOptions
{
    public const string SectionName = "Company";
    public string Name { get; set; } = "Örnek Yazılım A.Ş.";
    public string Address { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string TaxOffice { get; set; } = "";
    public string TaxNumber { get; set; } = "";
}

// QuestPDF: PDF'i C# kodu ile "layout" olarak tarif ederiz (HTML→PDF dönüştürücüsü yok, tarayıcı motoru gerekmez).
// Lisans: QuestPDF yıllık geliri 1M $ altındaki şirketler ve bireyler için ücretsiz (Community). Program başında bildirilir.
// Türkçe karakterler (ğüşıöç İ): QuestPDF'in gömülü varsayılan fontu (Lato) bunları içerir; font dosyası gerekmez.
public sealed class QuotePdfRenderer(IOptions<CompanyInfoOptions> options) : IQuotePdfRenderer
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");   // 1.234,56 biçimi
    private const string Accent = "#1F4E79";

    public byte[] Render(QuoteResponse q)
    {
        var seller = options.Value;
        string M(decimal v) => v.ToString("N2", Tr) + " " + q.Currency;

        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(t => t.FontSize(9.5f));

            page.Header().Row(row =>
            {
                row.RelativeItem().Column(c =>
                {
                    c.Item().Text(seller.Name).FontSize(15).Bold().FontColor(Accent);
                    if (seller.Address != "") c.Item().Text(seller.Address);
                    var contact = string.Join(" · ", new[] { seller.Phone, seller.Email }.Where(s => s != ""));
                    if (contact != "") c.Item().Text(contact);
                    if (seller.TaxNumber != "") c.Item().Text($"{seller.TaxOffice} V.D. · VKN {seller.TaxNumber}");
                });
                row.ConstantItem(170).AlignRight().Column(c =>
                {
                    c.Item().AlignRight().Text("FİYAT TEKLİFİ").FontSize(15).Bold();
                    c.Item().AlignRight().Text(q.Number).FontSize(11).SemiBold();
                    c.Item().AlignRight().Text($"Tarih: {q.IssueDate.ToString("dd.MM.yyyy", Tr)}");
                    c.Item().AlignRight().Text($"Geçerlilik: {q.ValidUntil.ToString("dd.MM.yyyy", Tr)}");
                });
            });

            page.Content().PaddingVertical(16).Column(col =>
            {
                col.Spacing(12);
                col.Item().Background(Colors.Grey.Lighten4).Padding(8).Column(c =>
                {
                    c.Item().Text("Sayın").FontColor(Colors.Grey.Darken1);
                    c.Item().Text(q.CompanyName).Bold();
                    if (q.ContactName is not null) c.Item().Text(q.ContactName);
                    c.Item().Text($"Konu: {q.DealTitle}");
                });

                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.ConstantColumn(22);   // #
                        c.RelativeColumn(4);    // Açıklama
                        c.RelativeColumn(1);    // Miktar
                        c.RelativeColumn(1.6f); // Birim fiyat
                        c.RelativeColumn(1);    // İskonto
                        c.RelativeColumn(0.8f); // KDV
                        c.RelativeColumn(1.7f); // Tutar
                    });
                    table.Header(h =>
                    {
                        foreach (var (text, right) in new[] { ("#", false), ("Açıklama", false), ("Miktar", true), ("Birim Fiyat", true),
                                                              ("İskonto", true), ("KDV", true), ("Tutar (KDV hariç)", true) })
                        {
                            var cell = h.Cell().Background(Accent).Padding(4);
                            (right ? cell.AlignRight() : cell).Text(text).FontColor(Colors.White).SemiBold();
                        }
                    });
                    foreach (var i in q.Items)
                    {
                        IContainer Cell() => table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(4).PaddingHorizontal(4);
                        Cell().Text(i.LineNo.ToString(Tr));
                        Cell().Text(i.Description);
                        Cell().AlignRight().Text(i.Quantity.ToString("0.###", Tr));
                        Cell().AlignRight().Text(i.UnitPrice.ToString("N2", Tr));
                        Cell().AlignRight().Text(i.DiscountRate == 0 ? "-" : "%" + i.DiscountRate.ToString("0.##", Tr));
                        Cell().AlignRight().Text("%" + i.VatRate.ToString("0.##", Tr));
                        Cell().AlignRight().Text(i.LineNet.ToString("N2", Tr));
                    }
                });

                col.Item().AlignRight().Width(310).Column(t =>
                {
                    void Line(string label, string value, bool bold = false)
                    {
                        t.Item().Row(r =>
                        {
                            var l = r.RelativeItem().Text(label);
                            var v = r.ConstantItem(120).AlignRight().Text(value);
                            if (bold) { l.Bold(); v.Bold(); }
                        });
                    }
                    Line("Ara toplam", M(q.Subtotal));
                    if (q.DiscountTotal != 0) Line("İskonto", "-" + M(q.DiscountTotal));
                    Line("Net toplam (KDV hariç)", M(q.NetTotal));
                    foreach (var v in q.VatBreakdown)                        // KDV oranına göre ayrı satırlar (%1, %10, %20)
                        Line($"KDV %{v.Rate.ToString("0.##", Tr)} (matrah {v.Base.ToString("N2", Tr)})", M(v.Vat));
                    t.Item().PaddingTop(4).BorderTop(1).BorderColor(Accent).PaddingTop(4).Row(r =>
                    {
                        r.RelativeItem().Text("GENEL TOPLAM").Bold().FontSize(11);
                        r.ConstantItem(120).AlignRight().Text(M(q.GrandTotal)).Bold().FontSize(11).FontColor(Accent);
                    });
                });

                if (!string.IsNullOrWhiteSpace(q.Notes))
                    col.Item().Column(c =>
                    {
                        c.Item().Text("Notlar").SemiBold();
                        c.Item().Text(q.Notes);
                    });
            });

            page.Footer().Row(r =>
            {
                r.RelativeItem().Text($"Bu teklif {q.ValidUntil.ToString("dd.MM.yyyy", Tr)} tarihine kadar geçerlidir.")
                    .FontSize(8).FontColor(Colors.Grey.Darken1);
                r.ConstantItem(80).AlignRight().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(8).FontColor(Colors.Grey.Darken1));
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        })).GeneratePdf();
    }
}
