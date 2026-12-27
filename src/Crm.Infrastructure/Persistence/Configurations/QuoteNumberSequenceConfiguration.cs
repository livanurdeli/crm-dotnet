using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

public class QuoteNumberSequenceConfiguration : IEntityTypeConfiguration<QuoteNumberSequence>
{
    public void Configure(EntityTypeBuilder<QuoteNumberSequence> e)
    {
        e.ToTable("quote_number_sequences");
        e.HasKey(s => s.Year);
        e.Property(s => s.Year).ValueGeneratedNever();
    }
}
