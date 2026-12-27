using System.Text.Json;
using System.Text.Json.Serialization;
using Crm.Application.Common.Security;
using Crm.Domain.Common;
using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Crm.Infrastructure.Auditing;

// Her SaveChanges'e araya giren tek sınıf, üç iş:
//   1) Audit alanları: eklenen kayda CreatedAt/CreatedBy, değişene UpdatedAt/UpdatedBy
//   2) Soft delete: Deleted durumundaki SoftDeletableEntity'yi Modified'a çevirip IsDeleted = true yapar
//      (servis "db.Remove(company)" yazar, veritabanına UPDATE gider)
//   3) Audit log: ChangeTracker'dan hangi alanın neyden neye değiştiğini okuyup audit_logs'a yazar
//
// Scoped kayıtlı (her DbContext'in kendi örneği): mevcut kullanıcıyı (Scoped ICurrentUser) alabilmek ve
// SavingChanges ile SavedChanges arasında bekleyen kayıtları güvenle tutabilmek için.
// Sınır: ExecuteUpdate/ExecuteDelete change tracker'ı atlar → interceptor ÇALIŞMAZ (audit yazılmaz). Bu yüzden
// silme işlemleri artık entity yükleyip Remove ile yapılıyor; toplu ExecuteUpdate'ler bilinçli istisnalar.
public sealed class AuditInterceptor(ICurrentUser currentUser, TimeProvider clock) : SaveChangesInterceptor
{
    // Audit log'a yazılmayacak alanlar: zaten log satırının kendisinde olan bilgiler ve teknik alanlar
    private static readonly HashSet<string> IgnoredProperties =
        ["Id", "CreatedAt", "CreatedBy", "UpdatedAt", "UpdatedBy", "DeletedAt", "DeletedBy", "Version"];

    private static readonly JsonSerializerOptions JsonOptions = new() { Converters = { new JsonStringEnumConverter() } };

    // Eklenen kayıtların id'si INSERT'ten sonra belli olur; o yüzden log satırlarını SavedChanges'te tamamlıyoruz.
    private readonly List<(EntityEntry Entry, string Action, Dictionary<string, object?> Changes)> _pending = [];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        if (eventData.Context is { } context)
            BeforeSave(context);
        return base.SavingChangesAsync(eventData, result, ct);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken ct = default)
    {
        if (eventData.Context is { } context && _pending.Count > 0)
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var userId = currentUser.IdOrNull;
            foreach (var (entry, action, changes) in _pending)
            {
                context.Set<AuditLog>().Add(new AuditLog
                {
                    EntityType = entry.Metadata.ClrType.Name,
                    EntityId = string.Join(",", entry.Metadata.FindPrimaryKey()!.Properties.Select(p => entry.Property(p.Name).CurrentValue)),
                    Action = action,
                    Changes = JsonSerializer.Serialize(changes, JsonOptions),
                    // Arka plan işinde (Excel içe aktarma) HTTP kullanıcısı yok: kaydı oluşturan kişiyi yaz
                    UserId = userId ?? (entry.Entity as AuditableEntity)?.CreatedBy,
                    Timestamp = now
                });
            }
            _pending.Clear();
            // İkinci SaveChanges: sadece AuditLog satırları (AuditableEntity değiller → yeni log üretmez, sonsuz döngü yok).
            // CrmDbContext.SaveChangesAsync bu ikisini tek transaction'a sarar: iş verisi ve logu birlikte yazılır.
            await context.SaveChangesAsync(ct);
        }
        return await base.SavedChangesAsync(eventData, result, ct);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => _pending.Clear();
    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken ct = default)
    {
        _pending.Clear();
        return Task.CompletedTask;
    }

    private void BeforeSave(DbContext context)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var userId = currentUser.IdOrNull;

        foreach (var entry in context.ChangeTracker.Entries<AuditableEntity>().ToList())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    if (entry.Entity.CreatedAt == default)          // Seed geçmiş tarih verdiyse koru
                        entry.Entity.CreatedAt = now;
                    entry.Entity.CreatedBy ??= userId;
                    _pending.Add((entry, "Created", NewValues(entry)));
                    break;

                case EntityState.Deleted when entry.Entity is SoftDeletableEntity soft:
                    entry.State = EntityState.Modified;             // DELETE yerine UPDATE
                    soft.IsDeleted = true;
                    soft.DeletedAt = now;
                    soft.DeletedBy = userId;
                    _pending.Add((entry, "Deleted", []));
                    break;

                case EntityState.Deleted:                           // Soft delete olmayan (ürün): gerçekten silinir
                    _pending.Add((entry, "Deleted", OldValues(entry)));
                    break;

                case EntityState.Modified:
                    var changes = ModifiedValues(entry);
                    var restored = entry.Entity is SoftDeletableEntity
                                   && entry.Property(nameof(SoftDeletableEntity.IsDeleted)) is { IsModified: true, CurrentValue: false };
                    changes.Remove(nameof(SoftDeletableEntity.IsDeleted));
                    if (changes.Count == 0 && !restored)
                        break;                                      // Gerçek bir değişiklik yok (aynı değer tekrar yazılmış)
                    entry.Entity.UpdatedAt = now;
                    entry.Entity.UpdatedBy = userId;
                    _pending.Add((entry, restored ? "Restored" : "Updated", changes));
                    break;
            }
        }
    }

    private static Dictionary<string, object?> NewValues(EntityEntry entry) =>
        entry.Properties
            .Where(p => !IgnoredProperties.Contains(p.Metadata.Name) && p.CurrentValue is not null && p.Metadata.Name != "IsDeleted")
            .ToDictionary(p => p.Metadata.Name, p => (object?)new { @new = p.CurrentValue });

    private static Dictionary<string, object?> OldValues(EntityEntry entry) =>
        entry.Properties
            .Where(p => !IgnoredProperties.Contains(p.Metadata.Name) && p.OriginalValue is not null)
            .ToDictionary(p => p.Metadata.Name, p => (object?)new { old = p.OriginalValue });

    // Sadece GERÇEKTEN değişen alanlar: change tracker "IsModified" der ama değer aynı olabilir (aynı adı tekrar yazmak)
    private static Dictionary<string, object?> ModifiedValues(EntityEntry entry) =>
        entry.Properties
            .Where(p => p.IsModified && !IgnoredProperties.Contains(p.Metadata.Name) && !Equals(p.OriginalValue, p.CurrentValue))
            .ToDictionary(p => p.Metadata.Name, p => (object?)new { old = p.OriginalValue, @new = p.CurrentValue });
}
