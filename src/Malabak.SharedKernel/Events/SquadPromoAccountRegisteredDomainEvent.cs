namespace Malabak.SharedKernel.Events;

/// <summary>Committed with account creation so campaign attribution can be processed through the identity outbox.</summary>
public sealed record SquadPromoAccountRegisteredDomainEvent(Guid PlayerId, string PublicCampaignCode) : DomainEvent;
