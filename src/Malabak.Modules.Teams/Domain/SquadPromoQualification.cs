using Malabak.Modules.Teams.Domain.Events;
using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Domain;

/// <summary>Durable record that a team has earned its one squad-promo reward.</summary>
public sealed class SquadPromoQualification : Entity<Guid>
{
    public Guid TeamId { get; private set; }
    public DateTime QualifiedAtUtc { get; private set; }
    public int QualifyingMemberCount { get; private set; }

    private SquadPromoQualification() { }

    public static Result<SquadPromoQualification> Create(Guid teamId, DateTime qualifiedAtUtc, int qualifyingMemberCount)
    {
        if (teamId == Guid.Empty || qualifyingMemberCount < 5)
        {
            return Result.Failure<SquadPromoQualification>(SquadPromoQualificationErrors.Invalid);
        }

        var qualification = new SquadPromoQualification
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            QualifiedAtUtc = qualifiedAtUtc,
            QualifyingMemberCount = qualifyingMemberCount,
            CreatedAtUtc = qualifiedAtUtc
        };

        qualification.RaiseDomainEvent(new SquadPromoQualifiedDomainEvent(
            teamId,
            qualification.Id,
            qualifiedAtUtc,
            qualifyingMemberCount));

        return Result.Success(qualification);
    }
}
