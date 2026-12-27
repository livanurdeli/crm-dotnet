namespace Crm.Domain.Enums;

// Satış hunisinin aşamaları. Veritabanında sayı yerine metin ("Proposal") olarak saklanır (bkz. DealConfiguration):
// sayı saklasaydık araya yeni aşama eklemek eski kayıtların anlamını bozabilirdi, metin hem güvenli hem okunaklı.
public enum DealStage
{
    New,            // Yeni
    Meeting,        // Görüşme
    Proposal,       // Teklif
    Negotiation,    // Pazarlık
    Won,            // Kazanıldı
    Lost            // Kaybedildi
}
