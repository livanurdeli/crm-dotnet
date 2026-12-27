namespace Crm.Domain.Common;

// Tüm entity'lerin ortak tabanı: kimlik (Id) + domain event'leri.
// Domain event = "domain'de önemli bir şey oldu" kaydı (ör. fırsat kazanıldı). Entity olayı kendisi üretir (Raise),
// ama kimin dinlediğini bilmez; kaydedilirken Infrastructure olayları outbox tablosuna yazar, arka plan işi
// handler'lara dağıtır (bkz. Infrastructure/Outbox). Böylece Deal, "bildirim gönder" veya "rapor cache'ini temizle"
// gibi işleri bilmek zorunda kalmaz.
public abstract class Entity
{
    public int Id { get; set; }

    private readonly List<IDomainEvent> _domainEvents = [];

    // Property değil metot: EF Core property'leri kolon/ilişki sanıp eşlemeye çalışır, metotlara dokunmaz.
    public IReadOnlyList<IDomainEvent> GetDomainEvents() => _domainEvents;
    public void ClearDomainEvents() => _domainEvents.Clear();
    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
}
