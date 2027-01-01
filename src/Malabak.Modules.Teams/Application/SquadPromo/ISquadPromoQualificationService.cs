namespace Malabak.Modules.Teams.Application.SquadPromo;

public interface ISquadPromoQualificationService
{
    Task EvaluateTeamAsync(Guid teamId, CancellationToken cancellationToken = default);
}
