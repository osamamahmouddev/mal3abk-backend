using Malabak.Modules.Teams.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Teams.Infrastructure.Configurations;

public sealed class TeamInvitationConfiguration : IEntityTypeConfiguration<TeamInvitation>
{
    public void Configure(EntityTypeBuilder<TeamInvitation> builder)
    {
        builder.ToTable("team_invitations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.InviteCode).HasMaxLength(12).IsRequired();
        builder.Property(x => x.Status).IsRequired();
        builder.Property(x => x.ExpiresAtUtc).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.TeamId, x.Status });
        builder.HasIndex(x => new { x.InvitedPlayerId, x.Status });
        builder.HasIndex(x => x.InviteCode)
            .IsUnique()
            .HasDatabaseName("UX_team_invitations_code");
        builder.HasIndex(x => new { x.TeamId, x.InvitedPlayerId })
            .IsUnique()
            .HasDatabaseName("UX_team_invitations_one_pending_player")
            .HasFilter("\"Status\" = 1 AND NOT \"IsDeleted\"");
    }
}
