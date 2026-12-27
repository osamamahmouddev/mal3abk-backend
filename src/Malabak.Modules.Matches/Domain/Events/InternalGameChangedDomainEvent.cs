using Malabak.SharedKernel;

namespace Malabak.Modules.Matches.Domain.Events;

public sealed record InternalGameChangedDomainEvent(
    Guid EventId, DateTime OccurredOnUtc, Guid GameId, Guid TeamId, string Title, string Action) : IDomainEvent;
