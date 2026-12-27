using Crm.Domain.Entities;
using Crm.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

public class LeadConfiguration : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> e)
    {
        e.ToTable("leads");
        e.Property(l => l.FirstName).HasMaxLength(100).IsRequired();
        e.Property(l => l.LastName).HasMaxLength(100).IsRequired();
        e.Property(l => l.Email).HasMaxLength(200);
        e.Property(l => l.Phone).HasMaxLength(30);
        e.Property(l => l.CompanyName).HasMaxLength(200).IsRequired();
        e.Property(l => l.Title).HasMaxLength(100);
        e.Property(l => l.Source).HasMaxLength(100);
        e.Property(l => l.Notes).HasMaxLength(2000);
        e.Property(l => l.Status).HasConversion<string>().HasMaxLength(20);

        e.HasOne<AppUser>().WithMany().HasForeignKey(l => l.OwnerId).OnDelete(DeleteBehavior.Restrict);
        // Dönüşümle oluşan kayıtlar silinirse lead'deki bağlantı boşalır (lead kalır)
        e.HasOne<Company>().WithMany().HasForeignKey(l => l.ConvertedCompanyId).OnDelete(DeleteBehavior.SetNull);
        e.HasOne<Contact>().WithMany().HasForeignKey(l => l.ConvertedContactId).OnDelete(DeleteBehavior.SetNull);
        e.HasOne<Deal>().WithMany().HasForeignKey(l => l.ConvertedDealId).OnDelete(DeleteBehavior.SetNull);

        e.HasIndex(l => new { l.OwnerId, l.Status });
        e.HasIndex(l => l.CreatedAt);
    }
}
