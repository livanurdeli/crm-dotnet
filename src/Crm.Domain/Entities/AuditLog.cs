namespace Crm.Domain.Entities;

// Değişiklik kaydı: hangi kayıt, ne oldu, kim, ne zaman ve hangi alan neyden neye.
// Changes JSON (PostgreSQL jsonb): {"Name": {"old": "Eski A.Ş.", "new": "Yeni A.Ş."}, "Phone": {...}}
// Sadece eklenir; hiçbir zaman güncellenmez veya silinmez. Audit kayıtları kullanıcı silinse de kalmalı → users'a FK yok.
public class AuditLog
{
    public long Id { get; set; }
    public string EntityType { get; set; } = "";    // "Company", "Deal"...
    public string EntityId { get; set; } = "";      // Metin: ileride Guid anahtarlı tablolar da loglanabilsin
    public string Action { get; set; } = "";        // Created, Updated, Deleted, Restored
    public string Changes { get; set; } = "{}";
    public int? UserId { get; set; }
    public DateTime Timestamp { get; set; }
}
