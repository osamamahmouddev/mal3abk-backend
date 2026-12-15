using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Malabak.SharedKernel.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Members.CaptaincyOffers;

internal static class CaptaincyOfferMapping
{
    public static CaptaincyOfferDto ToDto(CaptaincyOffer offer) => new(
        offer.Id,
        offer.TeamId,
        offer.FromPlayerId,
        offer.ToPlayerId,
        offer.Status,
        offer.ExpiresAtUtc,
        offer.CreatedAtUtc);
}

public sealed class CreateCaptaincyOfferHandler : ICommandHandler<CreateCaptaincyOfferCommand, Result<CaptaincyOfferDto>>
{
    private readonly ITeamsDbContext _db;
    private readonly IClock _clock;
    private readonly INotificationPublisher? _notifications;

    public CreateCaptaincyOfferHandler(ITeamsDbContext db, IClock clock, INotificationPublisher? notifications = null)
    {
        _db = db;
        _clock = clock;
        _notifications = notifications;
    }

    public async Task<Result<CaptaincyOfferDto>> HandleAsync(CreateCaptaincyOfferCommand command, CancellationToken cancellationToken = default)
    {
        await using var transaction = await TeamConcurrency.BeginAsync(_db, cancellationToken);
        await TeamConcurrency.LockTeamAsync(_db, command.TeamId, cancellationToken);

        var team = await _db.Teams.Include(t => t.Members).FirstOrDefaultAsync(t => t.Id == command.TeamId, cancellationToken);
        if (team is null)
        {
            return Result.Failure<CaptaincyOfferDto>(TeamErrors.NotFound);
        }

        if (team.CaptainId != command.FromPlayerId)
        {
            return Result.Failure<CaptaincyOfferDto>(TeamErrors.NotCaptain);
        }

        var target = team.Members.FirstOrDefault(m => m.PlayerId == command.ToPlayerId && m.IsActive);
        if (target is null)
        {
            return Result.Failure<CaptaincyOfferDto>(TeamErrors.MemberNotFound);
        }

        var now = _clock.UtcNow;
        var existing = await _db.CaptaincyOffers.FirstOrDefaultAsync(x => x.TeamId == team.Id && x.Status == CaptaincyOfferStatus.Pending, cancellationToken);
        if (existing is not null)
        {
            if (existing.ExpireIfNeeded(now))
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            else
            {
                return Result.Failure<CaptaincyOfferDto>(TeamErrors.CaptaincyOfferAlreadyPending);
            }
        }

        var offer = CaptaincyOffer.Create(team.Id, command.FromPlayerId, command.ToPlayerId, now);
        _db.CaptaincyOffers.Add(offer);
        await _db.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        if (_notifications is not null)
        {
            await _notifications.PublishAsync(new NotificationRequest(
                command.ToPlayerId,
                NotificationTypes.TeamCaptaincyOffered,
                new Dictionary<string, string>
                {
                    ["teamId"] = team.Id.ToString("D"),
                    ["offerId"] = offer.Id.ToString("D"),
                    ["teamName"] = team.Name
                },
                $"team-captaincy-offered:{offer.Id:D}"), cancellationToken);
        }

        return Result.Success(CaptaincyOfferMapping.ToDto(offer));
    }
}

public sealed class RespondCaptaincyOfferHandler : ICommandHandler<RespondCaptaincyOfferCommand, Result<CaptaincyOfferDto>>
{
    private readonly ITeamsDbContext _db;
    private readonly IClock _clock;
    private readonly INotificationPublisher? _notifications;

    public RespondCaptaincyOfferHandler(ITeamsDbContext db, IClock clock, INotificationPublisher? notifications = null)
    {
        _db = db;
        _clock = clock;
        _notifications = notifications;
    }

    public async Task<Result<CaptaincyOfferDto>> HandleAsync(RespondCaptaincyOfferCommand command, CancellationToken cancellationToken = default)
    {
        await using var transaction = await TeamConcurrency.BeginAsync(_db, cancellationToken);
        await TeamConcurrency.LockTeamAsync(_db, command.TeamId, cancellationToken);

        var offer = await _db.CaptaincyOffers.FirstOrDefaultAsync(x => x.Id == command.OfferId && x.TeamId == command.TeamId, cancellationToken);
        var team = await _db.Teams.Include(t => t.Members).FirstOrDefaultAsync(t => t.Id == command.TeamId, cancellationToken);
        if (offer is null || team is null)
        {
            return Result.Failure<CaptaincyOfferDto>(TeamErrors.NotFound);
        }

        if (offer.ToPlayerId != command.PlayerId)
        {
            return Result.Failure<CaptaincyOfferDto>(TeamErrors.CaptaincyOfferNotRecipient);
        }

        var now = _clock.UtcNow;
        var state = command.Accept ? offer.Accept(now) : offer.Decline(now);
        if (!state.IsSuccess)
        {
            return Result.Failure<CaptaincyOfferDto>(state.Error);
        }

        if (command.Accept)
        {
            var transfer = team.TransferCaptaincy(offer.ToPlayerId, offer.FromPlayerId, now);
            if (!transfer.IsSuccess)
            {
                return Result.Failure<CaptaincyOfferDto>(transfer.Error);
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        if (_notifications is not null)
        {
            await _notifications.PublishAsync(new NotificationRequest(
                offer.FromPlayerId,
                command.Accept ? NotificationTypes.TeamCaptaincyAccepted : NotificationTypes.TeamCaptaincyDeclined,
                new Dictionary<string, string>
                {
                    ["teamId"] = team.Id.ToString("D"),
                    ["offerId"] = offer.Id.ToString("D"),
                    ["teamName"] = team.Name
                },
                $"team-captaincy-response:{offer.Id:D}:{offer.Status}"), cancellationToken);
        }

        return Result.Success(CaptaincyOfferMapping.ToDto(offer));
    }
}

public sealed class CancelCaptaincyOfferHandler : ICommandHandler<CancelCaptaincyOfferCommand, Result>
{
    private readonly ITeamsDbContext _db;
    private readonly IClock _clock;

    public CancelCaptaincyOfferHandler(ITeamsDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<Result> HandleAsync(CancelCaptaincyOfferCommand command, CancellationToken cancellationToken = default)
    {
        await using var transaction = await TeamConcurrency.BeginAsync(_db, cancellationToken);
        await TeamConcurrency.LockTeamAsync(_db, command.TeamId, cancellationToken);
        var offer = await _db.CaptaincyOffers.FirstOrDefaultAsync(x => x.Id == command.OfferId && x.TeamId == command.TeamId, cancellationToken);
        if (offer is null)
        {
            return Result.Failure(TeamErrors.NotFound);
        }

        var team = await _db.Teams.AsNoTracking().FirstOrDefaultAsync(x => x.Id == command.TeamId, cancellationToken);
        if (team is null)
        {
            return Result.Failure(TeamErrors.NotFound);
        }

        if (team.CaptainId != command.CaptainPlayerId || offer.FromPlayerId != command.CaptainPlayerId)
        {
            return Result.Failure(TeamErrors.NotCaptain);
        }

        var result = offer.Cancel(_clock.UtcNow);
        if (!result.IsSuccess)
        {
            return result;
        }

        await _db.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return Result.Success();
    }
}

public sealed class GetPendingCaptaincyOfferHandler : IQueryHandler<GetPendingCaptaincyOfferQuery, Result<CaptaincyOfferDto?>>
{
    private readonly ITeamsDbContext _db;
    private readonly IClock _clock;

    public GetPendingCaptaincyOfferHandler(ITeamsDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<Result<CaptaincyOfferDto?>> HandleAsync(GetPendingCaptaincyOfferQuery query, CancellationToken cancellationToken = default)
    {
        var team = await _db.Teams.AsNoTracking().Include(x => x.Members).FirstOrDefaultAsync(x => x.Id == query.TeamId, cancellationToken);
        if (team is null)
        {
            return Result.Failure<CaptaincyOfferDto?>(TeamErrors.NotFound);
        }

        if (!team.Members.Any(x => x.PlayerId == query.RequestingPlayerId && x.IsActive))
        {
            return Result.Failure<CaptaincyOfferDto?>(TeamErrors.NotAuthorizedToManageRoster);
        }

        var offer = await _db.CaptaincyOffers.FirstOrDefaultAsync(x => x.TeamId == query.TeamId && x.Status == CaptaincyOfferStatus.Pending, cancellationToken);
        if (offer is null)
        {
            return Result.Success<CaptaincyOfferDto?>(null);
        }

        if (offer.ExpireIfNeeded(_clock.UtcNow))
        {
            await _db.SaveChangesAsync(cancellationToken);
            return Result.Success<CaptaincyOfferDto?>(null);
        }

        if (offer.FromPlayerId != query.RequestingPlayerId && offer.ToPlayerId != query.RequestingPlayerId)
        {
            return Result.Success<CaptaincyOfferDto?>(null);
        }

        return Result.Success<CaptaincyOfferDto?>(CaptaincyOfferMapping.ToDto(offer));
    }
}
