namespace Crm.Infrastructure.Persistence.Configurations;

// Teknik (Infrastructure'a ait) tablo: teklif numarası sayacı. Configuration dosyasının içinde duruyordu; entity ayrı dosyada.
// Namespace bilerek değiştirilmedi: migration snapshot'ı tipin tam adını (CLR adı) içeriyor.
// Yıl başına sayaç satırı: (2027, 41) → sıradaki teklif TKL-2027-0042
public class QuoteNumberSequence
{
    public int Year { get; set; }
    public int LastValue { get; set; }
}
