using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

public class QuoteConfiguration : IEntityTypeConfiguration<Quote>
{
    public void Configure(EntityTypeBuilder<Quote> e)
    {
        e.ToTable("quotes");
        e.Property(q => q.Number).HasMaxLength(20);
        e.HasIndex(q => q.Number).IsUnique();               // Silinmiş olsa bile numara tekrar kullanılmaz (filtre yok, bilerek)
        e.Property(q => q.Status).HasConversion<string>().HasMaxLength(20);
        e.Property(q => q.Currency).HasMaxLength(3);
        e.Property(q => q.Notes).HasMaxLength(2000);
        e.Property(q => q.RejectionReason).HasMaxLength(500);
        foreach (var p in new[] { nameof(Quote.Subtotal), nameof(Quote.DiscountTotal), nameof(Quote.NetTotal), nameof(Quote.VatTotal), nameof(Quote.GrandTotal) })
            e.Property(p).HasPrecision(18, 2);

        e.Property(q => q.Version).HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        e.HasOne(q => q.Deal).WithMany().HasForeignKey(q => q.DealId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne(q => q.Contact).WithMany().HasForeignKey(q => q.ContactId).OnDelete(DeleteBehavior.SetNull);
        e.HasMany(q => q.Items).WithOne().HasForeignKey(i => i.QuoteId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(q => new { q.DealId, q.IssueDate });
    }
}
