using Crm.Infrastructure.Persistence.Configurations;
using System.Linq.Expressions;
using System.Text;
using Crm.Domain.Common;
using Crm.Application.Common.Abstractions;
using Crm.Domain.Entities;
using Crm.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Crm.Infrastructure.Outbox;

namespace Crm.Infrastructure.Persistence;

// DbContext = veritabanıyla konuşan ana sınıf: sorguları SQL'e çevirir, değişiklikleri izler (change tracking),
// SaveChangesAsync() ile tek seferde yazar.
// IdentityDbContext: Identity'nin kullanıcı/rol tablolarını da içerir. IAppDbContext: Application'ın gördüğü yüz.
public class CrmDbContext(DbContextOptions<CrmDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<int>, int>(options), IAppDbContext
{
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<Deal> Deals => Set<Deal>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<DealStageHistory> DealStageHistory => Set<DealStageHistory>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Quote> Quotes => Set<Quote>();
    public DbSet<ImportJob> ImportJobs => Set<ImportJob>();
    public DbSet<CompanyAttachment> CompanyAttachments => Set<CompanyAttachment>();
    public DbSet<QuoteNumberSequence> QuoteNumberSequences => Set<QuoteNumberSequence>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);    // Önce Identity kendi tablolarını tanımlasın (AspNetUsers...)

        // Trigram araması için PostgreSQL eklentisi (CREATE EXTENSION IF NOT EXISTS pg_trgm). Adım 8.
        modelBuilder.HasPostgresExtension("pg_trgm");

        // Identity tablo adlarını bizim düzenimize çevir: "AspNetUserRoles" → "user_roles"
        modelBuilder.Entity<IdentityRole<int>>().ToTable("roles");
        modelBuilder.Entity<IdentityUserRole<int>>().ToTable("user_roles");
        modelBuilder.Entity<IdentityUserClaim<int>>().ToTable("user_claims");
        modelBuilder.Entity<IdentityUserLogin<int>>().ToTable("user_logins");
        modelBuilder.Entity<IdentityUserToken<int>>().ToTable("user_tokens");
        modelBuilder.Entity<IdentityRoleClaim<int>>().ToTable("role_claims");

        // Bu projedeki tüm IEntityTypeConfiguration<T> sınıflarını uygula (Persistence/Configurations/).
        // Yeni entity eklerken buraya dokunmaya gerek yok (Open/Closed).
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CrmDbContext).Assembly);

        // ---------- Soft delete: global query filter ----------
        // SoftDeletableEntity'den türeyen HER entity'ye "WHERE is_deleted = false" ekle. Tek tek yazmak yerine döngü:
        // yeni bir soft-deletable entity eklenince filtre kendiliğinden gelir. Silinenleri görmek: IgnoreQueryFilters().
        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(t => typeof(SoftDeletableEntity).IsAssignableFrom(t.ClrType) && t.BaseType is null))
        {
            var e = Expression.Parameter(entityType.ClrType, "e");
            var notDeleted = Expression.Lambda(Expression.Not(Expression.Property(e, nameof(SoftDeletableEntity.IsDeleted))), e);
            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(notDeleted);
            modelBuilder.Entity(entityType.ClrType).Property(nameof(SoftDeletableEntity.IsDeleted)).HasDefaultValue(false);
        }

        // ---------- Kolon adları ----------
        // TÜM tablolarda C# adının snake_case hâli (CreatedAt → created_at, PasswordHash → password_hash).
        // Her property için tek tek HasColumnName yazmak yerine kural tek yerde.
        // Configuration'da HasColumnName ile açıkça ad verilmiş kolonlara dokunma (ör. Deal.Version → xmin).
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
            foreach (var property in entity.GetProperties())
                if (property.FindAnnotation(RelationalAnnotationNames.ColumnName) is null)
                    property.SetColumnName(ToSnakeCase(property.Name));
    }

    // İş verisi + audit log satırları TEK transaction'da: AuditInterceptor, eklenen kayıtların id'sini öğrenmek için
    // logları ikinci bir SaveChanges ile yazar. Dışarıda zaten açık bir transaction varsa (lead dönüşümü) ona katılır.
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        if (Database.CurrentTransaction is not null
            || !ChangeTracker.Entries<AuditableEntity>().Any(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);

        await using var transaction = await Database.BeginTransactionAsync(ct);
        var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    private static string ToSnakeCase(string name)
    {
        var sb = new StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0)
                sb.Append('_');
            sb.Append(char.ToLowerInvariant(name[i]));
        }
        return sb.ToString();
    }
}
