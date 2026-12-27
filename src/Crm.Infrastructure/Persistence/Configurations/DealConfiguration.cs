using Crm.Domain.Entities;
using Crm.Domain.Enums;
using Crm.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

public class DealConfiguration : IEntityTypeConfiguration<Deal>
{
    public void Configure(EntityTypeBuilder<Deal> e)
    {
        e.ToTable("deals");
        e.Property(d => d.Title).HasMaxLength(200).IsRequired();
        e.Property(d => d.Amount).HasPrecision(18, 2);   // numeric(18,2): 16 hane + 2 kuruş
        e.Property(d => d.Currency).HasMaxLength(3).IsRequired();
        e.Property(d => d.Stage)
            .HasConversion<string>()                   // Enum'u sayı değil metin olarak sakla: 'Proposal'
            .HasMaxLength(20);

        e.Property(d => d.LostReason).HasMaxLength(500);

        // Optimistic concurrency: PostgreSQL'in sistem kolonu xmin. Tabloya yeni kolon EKLENMEZ (her satırda zaten var);
        // EF her UPDATE/DELETE'e "AND xmin = @version" ekler ve sonra yeni değeri geri okur.
        e.Property(d => d.Version)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        e.HasMany(d => d.StageHistory)
            .WithOne()
            .HasForeignKey(h => h.DealId)
            .OnDelete(DeleteBehavior.Cascade);         // Fırsat silinirse tarihçesi de gider

        e.HasOne(d => d.Company)
            .WithMany(c => c.Deals)
            .HasForeignKey(d => d.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);        // Fırsatı olan firma silinemez: satış geçmişi yanlışlıkla kaybolmasın

        e.HasOne(d => d.Contact)
            .WithMany(c => c.Deals)
            .HasForeignKey(d => d.ContactId)
            .OnDelete(DeleteBehavior.SetNull);         // Kişi silinirse fırsat kalır, sadece muhatabı boşalır.
                                                       // Not: opsiyonel FK'de EF varsayılanı "ClientSetNull"dır ve DB'de SET NULL
                                                       // oluşturmaz; ExecuteDelete ile silerken hata alırdık. O yüzden açıkça yazıyoruz.

        e.HasIndex(d => d.CompanyId);
        e.HasIndex(d => d.Stage);                      // Açık fırsat / aşamaya göre filtreleme sık yapılacak

        // Sahip (OwnerId) → users.id. Domain'de navigation yok (Domain Identity'yi bilmez), FK sadece burada.
        // RESTRICT: kayıtları olan kullanıcı silinemez; önce kayıtları başkasına atanmalı.
        e.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => x.OwnerId);                    // Görünürlük filtresi (WHERE owner_id = ANY(...)) her listede çalışır

        // ---------- Liste index'leri (Adım 8) ----------
        e.HasIndex(d => new { d.OwnerId, d.Stage, d.CreatedAt });   // "Benim açık fırsatlarım, en yeniler önce"
        e.HasIndex(d => new { d.CreatedAt, d.Id });                 // Varsayılan sıralama (-createdAt)
        e.HasIndex(d => new { d.Stage, d.ExpectedCloseDate });      // Aşama + kapanış tarihi aralığı (huni, gecikenler)
        e.HasIndex(d => d.Amount);                                  // Tutar aralığı ve -amount sıralaması
        e.HasIndex(d => new { d.Stage, d.ClosedAt });               // Dashboard: "son 12 ayda kazanılanlar" (Adım 11)
    }
}
