using Crm.Domain.Entities;
using Crm.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> e)
    {
        e.ToTable("notifications");
        e.Property(n => n.Type).HasMaxLength(50).IsRequired();
        e.Property(n => n.Title).HasMaxLength(200).IsRequired();
        e.Property(n => n.Message).HasMaxLength(1000).IsRequired();
        e.Property(n => n.Link).HasMaxLength(300);
        e.HasOne<AppUser>().WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(n => new { n.UserId, n.IsRead, n.CreatedAt });   // "Okunmamışlarım, en yeni önce" + okunmamış sayısı
    }
}
