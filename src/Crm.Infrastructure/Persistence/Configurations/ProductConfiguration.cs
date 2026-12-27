using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> e)
    {
        e.ToTable("products");
        e.Property(p => p.Name).HasMaxLength(200).IsRequired();
        e.Property(p => p.UnitPrice).HasPrecision(18, 2);
        e.Property(p => p.VatRate).HasPrecision(5, 2);   // 0.00 – 100.00
    }
}
