using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

public class QuoteItemConfiguration : IEntityTypeConfiguration<QuoteItem>
{
    public void Configure(EntityTypeBuilder<QuoteItem> e)
    {
        e.ToTable("quote_items");
        e.Property(i => i.Description).HasMaxLength(500);
        e.Property(i => i.Quantity).HasPrecision(18, 3);    // 2,5 saat, 1,250 kg...
        e.Property(i => i.DiscountRate).HasPrecision(5, 2);
        e.Property(i => i.VatRate).HasPrecision(5, 2);
        foreach (var p in new[] { nameof(QuoteItem.UnitPrice), nameof(QuoteItem.LineGross), nameof(QuoteItem.LineDiscount),
                                  nameof(QuoteItem.LineNet), nameof(QuoteItem.LineVat), nameof(QuoteItem.LineTotal) })
            e.Property(p).HasPrecision(18, 2);
        e.HasOne<Product>().WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.SetNull);
        e.HasIndex(i => new { i.QuoteId, i.LineNo }).IsUnique();
    }
}
