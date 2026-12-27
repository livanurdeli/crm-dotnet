namespace Crm.Domain.Common;

// Kim oluşturdu / kim değiştirdi bilgisi. Bu alanları servisler DOLDURMAZ: Infrastructure'daki
// AuditInterceptor her SaveChanges'te otomatik doldurur (cross-cutting concern: her yerde lazım, tek yerde yazılır).
// CreatedBy/UpdatedBy null olabilir: arka plan işleri ve seed bir kullanıcı adına çalışmaz.
public abstract class AuditableEntity : Entity
{
    public DateTime CreatedAt { get; set; }
    public int? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public int? UpdatedBy { get; set; }
}

// Soft delete: kayıt silinmez, işaretlenir. Global query filter (CrmDbContext) silinenleri tüm sorgulardan gizler;
// sadece çöp kutusu IgnoreQueryFilters() ile görür. "db.Remove(x)" yazmak yeterli: interceptor DELETE'i UPDATE'e çevirir.
public abstract class SoftDeletableEntity : AuditableEntity
{
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public int? DeletedBy { get; set; }

    public void Restore()
    {
        IsDeleted = false;
        DeletedAt = null;
        DeletedBy = null;
    }
}
