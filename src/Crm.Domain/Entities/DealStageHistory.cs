using Crm.Domain.Enums;

namespace Crm.Domain.Entities;

// Fırsatın her aşama geçişi bir satır: "kim, ne zaman, hangi aşamadan hangisine". Sadece eklenir, değiştirilmez.
// Huni raporlarında "Teklif aşamasında ortalama kaç gün kalıyor?" gibi soruların cevabı buradan çıkar.
public class DealStageHistory
{
    public int Id { get; set; }
    public int DealId { get; set; }
    public DealStage? FromStage { get; set; }    // null: fırsatın oluşturulması (ilk kayıt)
    public DealStage ToStage { get; set; }
    public string? Note { get; set; }            // Kaybedildi sebebi vb.
    public int ChangedById { get; set; }
    public DateTime ChangedAt { get; set; }
}
