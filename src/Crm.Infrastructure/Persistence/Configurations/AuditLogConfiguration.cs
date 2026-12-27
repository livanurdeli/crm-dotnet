using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> e)
    {
        e.ToTable("audit_logs");
        e.Property(a => a.EntityType).HasMaxLength(100).IsRequired();
        e.Property(a => a.EntityId).HasMaxLength(50).IsRequired();
        e.Property(a => a.Action).HasMaxLength(20).IsRequired();
        e.Property(a => a.Changes).HasColumnType("jsonb").IsRequired();   // jsonb: içinde sorgu yapılabilir (Changes ? 'Name')
        e.HasIndex(a => new { a.EntityType, a.EntityId, a.Timestamp });  // "Bu kaydın geçmişi" sorgusu
    }
}
