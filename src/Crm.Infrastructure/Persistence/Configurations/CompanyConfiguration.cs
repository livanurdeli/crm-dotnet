using Crm.Domain.Entities;
using Crm.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

// Company tablosunun ayarları kendi sınıfında (Fluent API). Yeni entity eklendikçe DbContext şişmez:
// her entity'nin bir IEntityTypeConfiguration sınıfı olur, DbContext bunları otomatik bulur.
// İlişkiler (Contacts, Deals, Activities) "N" tarafının configuration'ında tanımlı: foreign key orada durur.
public class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> e)
    {
        e.ToTable("companies");                        // Tablo adı (PostgreSQL'de küçük harf alışkanlıktır)
        e.HasKey(c => c.Id);                           // Primary key
        e.Property(c => c.Name)
            .HasMaxLength(200)                         // varchar(200) — CompanyValidators'taki sınırla aynı
            .IsRequired();                             // NOT NULL
        e.Property(c => c.Industry).HasMaxLength(100);
        e.Property(c => c.TaxNumber).HasMaxLength(10);
        e.Property(c => c.Phone).HasMaxLength(30);
        e.Property(c => c.Address).HasMaxLength(500);

        // Aynı vergi numarası iki firmada olamaz. PostgreSQL'de UNIQUE index birden çok NULL'a izin verir,
        // yani vergi no'su girilmemiş firmalar sorun çıkarmaz.
        // Kısmi (filtered) unique index: sadece SİLİNMEMİŞ firmalar arasında benzersiz (Adım 10). Silinen firmanın
        // vergi no'su yeni bir firmada kullanılabilir; çöp kutusundan geri getirirken çakışma kontrol edilir.
        e.HasIndex(c => c.TaxNumber).IsUnique().HasFilter("is_deleted = false");

        // Sahip (OwnerId) → users.id. Domain'de navigation yok (Domain Identity'yi bilmez), FK sadece burada.
        // RESTRICT: kayıtları olan kullanıcı silinemez; önce kayıtları başkasına atanmalı.
        e.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => x.OwnerId);                    // Görünürlük filtresi (WHERE owner_id = ANY(...)) her listede çalışır

        // ---------- Liste index'leri (Adım 8; ölçümler README'de) ----------
        // Varsayılan sıralama "ORDER BY name, id LIMIT 20": index sıralı olduğu için tabloyu sıralamadan ilk 20'yi okur.
        e.HasIndex(c => new { c.Name, c.Id });
        // "En yeniler önce" + keyset pagination: WHERE (created_at, id) < (...) ORDER BY created_at DESC, id DESC.
        // B-tree iki yönde de taranabilir; DESC sıralama için ayrıca DESC index gerekmez.
        e.HasIndex(c => new { c.CreatedAt, c.Id });
        // Sektör filtresi + ada göre sıralama: bileşik index'in İLK kolonu eşitlikle filtrelenen kolon olmalı.
        e.HasIndex(c => new { c.Industry, c.Name });
        // Adın içinde arama (LIKE '%metin%'): B-tree baştaki % yüzünden işe yaramaz → trigram (pg_trgm) GIN index.
        // lower(name) üzerinde olduğu için EF modeli ifade edemiyor; migration'da SQL ile oluşturuluyor (AddListIndexes).
    }
}
