using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Domain.Events;

public sealed record SquadPromoQualifiedDomainEvent(
    Guid TeamId,
    Guid QualificationId,
    DateTime QualifiedAtUtc,
    int QualifyingMemberCount) : DomainEvent;
