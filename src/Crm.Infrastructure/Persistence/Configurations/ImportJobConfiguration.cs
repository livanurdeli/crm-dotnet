using System.Text.Json;
using Crm.Domain.Entities;
using Crm.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

public class ImportJobConfiguration : IEntityTypeConfiguration<ImportJob>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<ImportJob> e)
    {
        e.ToTable("import_jobs");
        e.Property(j => j.Kind).HasMaxLength(30);
        e.Property(j => j.FileName).HasMaxLength(200);
        e.Property(j => j.StorageKey).HasMaxLength(100);
        e.Property(j => j.Status).HasConversion<string>().HasMaxLength(20);
        e.Property(j => j.FailureReason).HasMaxLength(500);

        // Hata listesi tek jsonb kolonunda: ayrı tablo gerekmez (hep birlikte okunur, hiç sorgulanmaz).
        // ValueComparer: EF listenin İÇİNİN değiştiğini (Add) fark etsin diye; yoksa sadece referans karşılaştırır.
        e.Property(j => j.Errors)
            .HasColumnType("jsonb")
            .HasConversion(
                v => JsonSerializer.Serialize(v, Json),
                v => JsonSerializer.Deserialize<List<ImportRowError>>(v, Json) ?? new List<ImportRowError>(),
                new ValueComparer<List<ImportRowError>>(
                    (a, b) => a!.SequenceEqual(b!),
                    v => v.Aggregate(0, (h, x) => HashCode.Combine(h, x.GetHashCode())),
                    v => v.ToList()));

        e.HasOne<AppUser>().WithMany().HasForeignKey(j => j.CreatedById).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(j => new { j.CreatedById, j.Id });
    }
}

public class CompanyAttachmentConfiguration : IEntityTypeConfiguration<CompanyAttachment>
{
    public void Configure(EntityTypeBuilder<CompanyAttachment> e)
    {
        e.ToTable("company_attachments");
        e.Property(a => a.FileName).HasMaxLength(200);
        e.Property(a => a.ContentType).HasMaxLength(100);
        e.Property(a => a.StorageKey).HasMaxLength(100);
        e.Property(a => a.Sha256).HasMaxLength(64).IsFixedLength();
        e.HasIndex(a => a.StorageKey).IsUnique();
        e.HasOne<Company>().WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(a => new { a.CompanyId, a.CreatedAt });
    }
}
