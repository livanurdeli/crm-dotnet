using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Crm.Application.Common.Abstractions;

// Application'ın veritabanından beklediği şey. Gerçeği Infrastructure'daki CrmDbContext.
// Servisler somut DbContext'e değil buna bağımlı (Dependency Inversion); Application PostgreSQL'i bilmez.
//
// Tartışma (Repository pattern): Burada DbSet<T> açmak, Application'ı EF Core'a bağlar. Alternatif,
// ICompanyRepository gibi repository interface'leri tanımlamaktır; ama DbSet zaten bir repository,
// DbContext zaten bir unit of work. Üstüne bir katman daha koymak çoğu projede sadece tekrar üretir
// ve EF'in projection/Include gibi güçlü yanlarını saklar. Bu projede bilinçli olarak DbSet'i açıyoruz.
public interface IAppDbContext
{
    DbSet<Company> Companies { get; }
    DbSet<Contact> Contacts { get; }
    DbSet<Deal> Deals { get; }
    DbSet<Activity> Activities { get; }
    DbSet<Product> Products { get; }
    DbSet<Lead> Leads { get; }
    DbSet<DealStageHistory> DealStageHistory { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<Quote> Quotes { get; }
    DbSet<ImportJob> ImportJobs { get; }
    DbSet<CompanyAttachment> CompanyAttachments { get; }

    // Açık transaction gerektiğinde (lead dönüşümü: birden çok SaveChanges tek işlem gibi). DbContext'te zaten var.
    DatabaseFacade Database { get; }

    // Bir entity'nin izleme bilgisi; optimistic concurrency'de "istemcinin gördüğü sürüm" buradan verilir.
    EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class;

    // Toplu işlemlerde (Excel içe aktarma) parti sonrası ChangeTracker.Clear() için
    ChangeTracker ChangeTracker { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
