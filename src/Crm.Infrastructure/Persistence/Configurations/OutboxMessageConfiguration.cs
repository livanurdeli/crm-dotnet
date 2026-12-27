using Crm.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

public class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> e)
    {
        e.ToTable("outbox_messages");
        e.Property(m => m.Type).HasMaxLength(300).IsRequired();
        e.Property(m => m.Payload).HasColumnType("jsonb").IsRequired();
        e.Property(m => m.Error).HasMaxLength(2000);
        // Sadece işlenmemişleri tutan kısmi (partial) index: işlenen milyonlarca satır index'i şişirmez
        e.HasIndex(m => m.OccurredAt).HasFilter("processed_at IS NULL");
    }
}
