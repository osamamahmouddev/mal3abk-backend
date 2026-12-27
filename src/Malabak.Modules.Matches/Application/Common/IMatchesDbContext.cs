using Malabak.Modules.Matches.Domain;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Matches.Application.Common;

public interface IMatchesDbContext
{
    DbSet<TeamChallenge> TeamChallenges { get; }
    DbSet<ChallengeEvent> ChallengeEvents { get; }
    DbSet<Match> Matches { get; }
    DbSet<InternalGame> InternalGames { get; }
    DbSet<MatchAttendance> MatchAttendance { get; }
    DbSet<MatchResultAuditRecord> MatchResultAuditRecords { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
