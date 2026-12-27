namespace Crm.Infrastructure.Outbox;

// OUTBOX PATTERN: domain event'ler, iş verisiyle AYNI transaction'da bu tabloya yazılır. Arka plan işi
// (OutboxProcessor) tabloyu okuyup olayları handler'lara dağıtır.
// Neden doğrudan handler'ı çağırmıyoruz? "Fırsatı kaydet, sonra e-posta gönder" iki ayrı işlem: kayıt başarılı olup
// e-posta patlarsa ya da e-posta gidip kayıt geri alınırsa sistem tutarsız kalır. Outbox ile "olay kaydedildi" garantisi
// veritabanının transaction'ına bağlanır; gönderim başarısız olursa tekrar denenir (en az bir kez teslim).
public class OutboxMessage
{
    public Guid Id { get; set; }
    public string Type { get; set; } = "";          // Olayın tam tip adı (Crm.Domain.Events.DealWonEvent)
    public string Payload { get; set; } = "";       // JSON
    public DateTime OccurredAt { get; set; }
    public DateTime? ProcessedAt { get; set; }      // null = henüz işlenmedi
    public int Attempts { get; set; }
    public string? Error { get; set; }              // Son hata (işlenemediyse)
}
