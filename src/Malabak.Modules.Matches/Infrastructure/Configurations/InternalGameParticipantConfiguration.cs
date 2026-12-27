using Malabak.Modules.Matches.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Matches.Infrastructure.Configurations;

public sealed class InternalGameParticipantConfiguration : IEntityTypeConfiguration<InternalGameParticipant>
{
    public void Configure(EntityTypeBuilder<InternalGameParticipant> builder)
    {
        builder.ToTable("internal_game_participants");
        builder.HasKey(x => x.Id);
        // New RSVP children already have application-generated ids. EF must insert
        // them when it discovers them on an existing tracked game, not attach as updates.
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.PositionIndex).IsRequired(false);
        builder.HasIndex(x => new { x.InternalGameId, x.PlayerId }).IsUnique();
        builder.HasIndex(x => x.PlayerId);
    }
}
