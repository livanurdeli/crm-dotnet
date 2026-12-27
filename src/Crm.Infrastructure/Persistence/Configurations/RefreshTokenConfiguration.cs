using Crm.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> e)
    {
        e.ToTable("refresh_tokens");
        e.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();        // SHA-256 = 32 bayt = 64 hex karakter
        e.Property(t => t.ReplacedByTokenHash).HasMaxLength(64);
        e.HasIndex(t => t.TokenHash).IsUnique();                            // Yenilemede hash ile aranır

        e.HasOne(t => t.User)
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);         // Kullanıcı silinince token'ları da gider
    }
}
