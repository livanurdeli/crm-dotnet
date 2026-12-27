using Crm.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

public class ContactConfiguration : IEntityTypeConfiguration<Contact>
{
    public void Configure(EntityTypeBuilder<Contact> e)
    {
        e.ToTable("contacts");
        e.Property(c => c.FirstName).HasMaxLength(100).IsRequired();
        e.Property(c => c.LastName).HasMaxLength(100).IsRequired();
        e.Property(c => c.Title).HasMaxLength(100);
        e.Property(c => c.Email).HasMaxLength(200);
        e.Property(c => c.Phone).HasMaxLength(30);

        // 1-N ilişki: bir Contact'ın bir Company'si var, bir Company'nin çok Contact'ı var.
        e.HasOne(c => c.Company)
            .WithMany(co => co.Contacts)
            .HasForeignKey(c => c.CompanyId)
            .OnDelete(DeleteBehavior.Cascade);         // Firma silinince kişileri de silinir (ON DELETE CASCADE)

        e.HasIndex(c => c.CompanyId);                  // "Bu firmanın kişileri" sorgusu hızlı olsun (EF FK'lere zaten koyar; açıkça yazıyoruz)
    }
}
