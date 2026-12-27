using Crm.Domain.Entities;
using Crm.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

public class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> e)
    {
        e.ToTable("activities");
        e.Property(a => a.Type).HasConversion<string>().HasMaxLength(20);
        e.Property(a => a.Subject).HasMaxLength(200).IsRequired();
        e.Property(a => a.Notes).HasMaxLength(2000);

        e.HasOne(a => a.Company)
            .WithMany(c => c.Activities)
            .HasForeignKey(a => a.CompanyId)
            .OnDelete(DeleteBehavior.Cascade);         // Firma silinince aktiviteleri de gider

        e.HasOne(a => a.Contact)
            .WithMany(c => c.Activities)
            .HasForeignKey(a => a.ContactId)
            .OnDelete(DeleteBehavior.SetNull);         // Kişi/fırsat silinirse aktivite firmada kalır

        e.HasOne(a => a.Deal)
            .WithMany(d => d.Activities)
            .HasForeignKey(a => a.DealId)
            .OnDelete(DeleteBehavior.SetNull);

        e.HasIndex(a => a.CompanyId);
        e.HasIndex(a => a.DueAt);                      // "Yaklaşan aktiviteler" sorguları için (Adım 12)
        // Hatırlatma job'ı her dakika "tamamlanmamış ve hatırlatılmamış" olanlara bakar: kısmi index sadece onları tutar
        // İsimli index: aynı kolona ikinci bir HasIndex(a => a.DueAt) yazmak EF'te YENİ index değil, aynı index'in ayarı olur
        e.HasIndex(a => a.DueAt, "ix_activities_pending_reminders")
            .HasFilter("is_completed = false AND reminder_sent_at IS NULL AND is_deleted = false");
    }
}
