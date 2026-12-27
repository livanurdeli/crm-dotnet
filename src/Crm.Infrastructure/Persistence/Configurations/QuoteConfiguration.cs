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

// Yıl başına sayaç satırı: (2027, 41) → sıradaki teklif TKL-2027-0042
public class QuoteNumberSequence
{
    public int Year { get; set; }
    public int LastValue { get; set; }
}

public class QuoteNumberSequenceConfiguration : IEntityTypeConfiguration<QuoteNumberSequence>
{
    public void Configure(EntityTypeBuilder<QuoteNumberSequence> e)
    {
        e.ToTable("quote_number_sequences");
        e.HasKey(s => s.Year);
        e.Property(s => s.Year).ValueGeneratedNever();
    }
}
