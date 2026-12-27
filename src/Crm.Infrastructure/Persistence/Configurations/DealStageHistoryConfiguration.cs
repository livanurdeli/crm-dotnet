using Crm.Domain.Entities;
using Crm.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

public class DealStageHistoryConfiguration : IEntityTypeConfiguration<DealStageHistory>
{
    public void Configure(EntityTypeBuilder<DealStageHistory> e)
    {
        e.ToTable("deal_stage_history");
        e.Property(h => h.FromStage).HasConversion<string>().HasMaxLength(20);
        e.Property(h => h.ToStage).HasConversion<string>().HasMaxLength(20);
        e.Property(h => h.Note).HasMaxLength(500);
        e.HasOne<AppUser>().WithMany().HasForeignKey(h => h.ChangedById).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(h => new { h.DealId, h.ChangedAt });
    }
}
