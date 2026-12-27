using Crm.Domain.Common;
using Crm.Domain.Enums;

namespace Crm.Domain.Entities;

// Activity = Müşteriyle yapılan/yapılacak iş: arama, toplantı, e-posta veya not.
// Her zaman bir firmaya bağlıdır; isteğe bağlı olarak o firmadaki bir kişiye ve/veya fırsata da bağlanabilir.
public class Activity : SoftDeletableEntity
{
    public ActivityType Type { get; set; }
    public string Subject { get; set; } = "";
    public string? Notes { get; set; }
    public DateTime DueAt { get; set; }         // Ne zaman yapılacak/yapıldı (UTC)
    public bool IsCompleted { get; set; }
    public DateTime? ReminderSentAt { get; set; }   // Hatırlatma bildirimi gönderildi mi (Adım 12; tekrar gönderilmesin)

    public int CompanyId { get; set; }
    public Company Company { get; set; } = null!;

    public int? ContactId { get; set; }
    public Contact? Contact { get; set; }

    public int? DealId { get; set; }
    public Deal? Deal { get; set; }
}
