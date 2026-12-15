using Malabak.Modules.Matches.Application.Common;
using Malabak.Modules.Matches.Domain;
using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Application.Matches.Attendance;

public sealed record UpdateMatchAttendanceCommand(
    Guid MatchId,
    Guid PlayerId,
    MatchAttendanceStatus Status) : ICommand<Result<MatchAttendanceSummaryDto>>;

public sealed record GetMatchAttendanceQuery(
    Guid MatchId,
    Guid PlayerId) : IQuery<Result<MatchAttendanceSummaryDto>>;
