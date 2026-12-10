using Malabak.Modules.Community.Application.Common;
using Malabak.Modules.Community.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Community.Infrastructure;

public sealed class CommunityDbContext : BaseDbContext, ICommunityDbContext
{
    public const string Schema = CommunityModule.Schema;

    public override string ModuleSchema => Schema;

    public DbSet<ChatRoom> ChatRooms => Set<ChatRoom>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<ChatMessageMention> ChatMessageMentions => Set<ChatMessageMention>();
    public DbSet<ChatMute> ChatMutes => Set<ChatMute>();
    public DbSet<ChatBan> ChatBans => Set<ChatBan>();
    public DbSet<ChatReport> ChatReports => Set<ChatReport>();
    public DbSet<ChatMessageReaction> ChatMessageReactions => Set<ChatMessageReaction>();
    public DbSet<ChatRoomReadState> ChatRoomReadStates => Set<ChatRoomReadState>();

    public CommunityDbContext(DbContextOptions<CommunityDbContext> options, IClock? clock = null)
        : base(options, clock)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CommunityDbContext).Assembly);
    }
}
