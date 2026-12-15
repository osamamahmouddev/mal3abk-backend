namespace Malabak.Modules.Matches.Application.Common;

public sealed record TeamBusyIntervalDto(
    DateTime StartUtc,
    DateTime EndUtc,
    string Source);

public sealed record TeamAvailabilityDto(
    Guid TeamId,
    DateTime FromUtc,
    DateTime ToUtc,
    int DurationMinutes,
    IReadOnlyList<TeamBusyIntervalDto> BusyIntervals,
    IReadOnlyList<DateTime> AvailableStartsUtc);
