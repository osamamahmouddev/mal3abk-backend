using Malabak.Modules.Teams.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Teams.Infrastructure.Configurations;

public sealed class TeamFollowConfiguration : IEntityTypeConfiguration<TeamFollow>
{
    public void Configure(EntityTypeBuilder<TeamFollow> builder)
    {
        builder.ToTable("team_follows");
        builder.HasKey(follow => follow.Id);
        builder.Property(follow => follow.SourceTeamId).IsRequired();
        builder.Property(follow => follow.TargetTeamId).IsRequired();
        builder.HasIndex(follow => new { follow.SourceTeamId, follow.TargetTeamId }).IsUnique();
        builder.HasIndex(follow => new { follow.TargetTeamId, follow.CreatedAtUtc });
        builder.Property(follow => follow.RowVersion).IsRowVersion();
    }
}
