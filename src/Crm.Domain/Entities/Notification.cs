namespace Crm.Domain.Entities;

// Kullanıcıya gösterilen bildirim (zil ikonu). Hem veritabanında saklanır (çevrimdışıyken gelenler kaybolmasın,
// okundu/okunmadı tutulsun) hem de o an bağlıysa SignalR ile anında ekranına gönderilir.
public class Notification
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public string Type { get; set; } = "";      // DealAssigned, DealWon, ActivityReminder, DealsOverdue, ImportCompleted...
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? Link { get; set; }           // Ön yüzde tıklanınca gidilecek yer: "/deals/42"
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }
}
