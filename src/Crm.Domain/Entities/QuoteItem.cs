using Crm.Domain.Common;

namespace Crm.Domain.Entities;

// Teklif kalemi. Hesaplanan alanlar (LineGross...LineTotal) veritabanında da saklanır: teklif gönderildikten sonra
// ürünün fiyatı veya KDV oranı değişse bile teklif belgesi DEĞİŞMEMELİ (belgenin o anki fotoğrafı).
public class QuoteItem
{
    public int Id { get; set; }
    public int QuoteId { get; set; }
    public int? ProductId { get; set; }          // Katalogdan seçildiyse; serbest metin kalem de olabilir
    public int LineNo { get; set; }
    public string Description { get; set; } = "";
    public decimal Quantity { get; set; }        // decimal(18,3): 2,5 saat danışmanlık
    public decimal UnitPrice { get; set; }       // KDV hariç
    public decimal DiscountRate { get; set; }    // İskonto %, 0–100
    public decimal VatRate { get; set; }         // KDV %, 0 / 1 / 10 / 20

    public decimal LineGross { get; private set; }     // Miktar × birim fiyat
    public decimal LineDiscount { get; private set; }  // İskonto tutarı
    public decimal LineNet { get; private set; }       // İskontolu, KDV hariç
    public decimal LineVat { get; private set; }       // KDV tutarı
    public decimal LineTotal { get; private set; }     // KDV dahil

    // Kalem bazında yuvarlama: her ara sonuç 2 haneye yuvarlanır, toplamlar yuvarlanmış kalemlerin toplamıdır.
    // Böylece belgedeki satırları elle toplayan müşteri aynı genel toplamı bulur (kuruş farkı çıkmaz).
    public void Calculate()
    {
        LineGross = Money.Round(Quantity * UnitPrice);
        LineDiscount = Money.Round(LineGross * DiscountRate / 100m);
        LineNet = LineGross - LineDiscount;
        LineVat = Money.Round(LineNet * VatRate / 100m);
        LineTotal = LineNet + LineVat;
    }
}
