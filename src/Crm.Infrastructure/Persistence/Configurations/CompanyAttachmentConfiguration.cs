using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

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
