using Crm.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Crm.Api.Data;

// DbContext = veritabanıyla konuşan ana sınıf. Bir "çalışma oturumu" gibidir:
// sorguları SQL'e çevirir, yüklediği nesnelerdeki değişiklikleri izler (change tracking)
// ve SaveChangesAsync() çağrılınca bu değişiklikleri tek seferde veritabanına yazar.
// Primary constructor (C# 12): options parametresi doğrudan base sınıfa iletilir.
public class CrmDbContext(DbContextOptions<CrmDbContext> options) : DbContext(options)
{
    // DbSet<T> = veritabanındaki bir tablo. Üzerinde LINQ ile sorgu yazarız (Companies.Where(...)).
    public DbSet<Company> Companies => Set<Company>();

    // Tablo/kolon ayarları burada yapılır (Fluent API). Adım 3'te bunları ayrı
    // IEntityTypeConfiguration<T> sınıflarına taşıyacağız.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Company>(e =>
        {
            e.ToTable("companies");                        // Tablo adı (PostgreSQL'de küçük harf alışkanlıktır)
            e.HasKey(c => c.Id);                           // Primary key (Id adı zaten kural gereği PK olurdu, açıkça yazıyoruz)
            e.Property(c => c.Id).HasColumnName("id");     // Kolon adları: snake_case
            e.Property(c => c.Name)
                .HasColumnName("name")
                .HasMaxLength(200)                         // varchar(200)
                .IsRequired();                             // NOT NULL
            e.Property(c => c.Industry).HasColumnName("industry").HasMaxLength(100);
            e.Property(c => c.Phone).HasColumnName("phone").HasMaxLength(30);
            e.Property(c => c.CreatedAt).HasColumnName("created_at");  // DateTime(UTC) -> timestamp with time zone
        });
    }
}
