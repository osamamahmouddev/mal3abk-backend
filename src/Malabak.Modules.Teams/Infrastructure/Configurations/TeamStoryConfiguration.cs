using Malabak.Modules.Teams.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Malabak.Modules.Teams.Infrastructure.Configurations;

public sealed class TeamStoryConfiguration : IEntityTypeConfiguration<TeamStory>
{
    public void Configure(EntityTypeBuilder<TeamStory> builder)
    {
        builder.ToTable("team_stories");
        builder.HasKey(story => story.Id);
        builder.Property(story => story.TeamId).IsRequired();
        builder.Property(story => story.MediaId).IsRequired();
        builder.Property(story => story.CreatedByPlayerId).IsRequired();
        builder.Property(story => story.ExpiresAtUtc).IsRequired();
        builder.HasIndex(story => new { story.TeamId, story.ExpiresAtUtc });
        builder.HasIndex(story => story.MediaId).IsUnique();
        builder.Property(story => story.RowVersion).IsRowVersion();
    }
}
