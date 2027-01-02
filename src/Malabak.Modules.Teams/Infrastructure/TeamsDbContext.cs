using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Infrastructure;

public sealed class TeamsDbContext : BaseDbContext, ITeamsDbContext
{
    public const string Schema = "teams";
    public override string ModuleSchema => Schema;

    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<TeamJoinRequest> TeamJoinRequests => Set<TeamJoinRequest>();
    public DbSet<TeamFairPlayReport> FairPlayReports => Set<TeamFairPlayReport>();
    public DbSet<CaptaincyOffer> CaptaincyOffers => Set<CaptaincyOffer>();
    public DbSet<TeamInvitation> TeamInvitations => Set<TeamInvitation>();
    public DbSet<SquadPromoInvite> SquadPromoInvites => Set<SquadPromoInvite>();
    public DbSet<SquadPromoReferral> SquadPromoReferrals => Set<SquadPromoReferral>();
    public DbSet<SquadPromoQualification> SquadPromoQualifications => Set<SquadPromoQualification>();
    public DbSet<SquadPromoReward> SquadPromoRewards => Set<SquadPromoReward>();
    public DbSet<TeamFollow> TeamFollows => Set<TeamFollow>();
    public DbSet<TeamStory> TeamStories => Set<TeamStory>();

    public TeamsDbContext(
        DbContextOptions<TeamsDbContext> options,
        IClock? clock = null)
        : base(options, clock)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TeamsDbContext).Assembly);
    }
}
