using Malabak.Modules.Teams.Application.Common;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Teams.Application.Teams.Settings.UpdateTeamProfile;

public sealed class UpdateTeamProfileHandler : ICommandHandler<UpdateTeamProfileCommand, Result>
{
    private static readonly HashSet<string> _allowedTeamColors = new(StringComparer.OrdinalIgnoreCase)
    {
        "#2E55AD",
        "#1B6E3E",
        "#F5B62B",
        "#0F1B3D",
        "#D63B2F"
    };

    private readonly ITeamsDbContext _dbContext;
    private readonly IClock _clock;
    private readonly ITeamSlugGenerator _slugGenerator;

    public UpdateTeamProfileHandler(
        ITeamsDbContext dbContext,
        IClock clock,
        ITeamSlugGenerator slugGenerator)
    {
        _dbContext = dbContext;
        _clock = clock;
        _slugGenerator = slugGenerator;
    }

    public async Task<Result> HandleAsync(
        UpdateTeamProfileCommand command,
        CancellationToken cancellationToken = default)
    {
        var team = await _dbContext.Teams
            .Include(item => item.Members)
            .FirstOrDefaultAsync(item => item.Id == command.TeamId, cancellationToken);

        if (team is null)
        {
            return Result.Failure(TeamErrors.NotFound);
        }

        var caller = team.Members.FirstOrDefault(member =>
            member.PlayerId == command.CallerPlayerId && member.IsActive);
        if (caller is null ||
            (caller.Role != TeamRole.Captain && caller.Role != TeamRole.ViceCaptain))
        {
            return Result.Failure(TeamErrors.NotCaptainOrViceCaptain);
        }

        if (string.IsNullOrWhiteSpace(command.Name))
        {
            return Result.Failure(TeamErrors.InvalidName);
        }

        if (string.IsNullOrWhiteSpace(command.City) || string.IsNullOrWhiteSpace(command.Governorate))
        {
            return Result.Failure(TeamErrors.InvalidLocation);
        }

        var name = command.Name.Trim();
        var city = command.City.Trim();
        if (name.Length is < 2 or > 100 || (command.Description?.Length ?? 0) > 500 ||
            command.Governorate.Trim().Length > 100 || city.Length > 100 ||
            (command.District?.Length ?? 0) > 100)
        {
            return Result.Failure(TeamErrors.InvalidName);
        }

        var duplicateName = await _dbContext.Teams.AnyAsync(
            item => item.Id != team.Id && item.SuspendedAtUtc == null &&
                item.Name.ToLower() == name.ToLower() &&
                item.City.ToLower() == city.ToLower(),
            cancellationToken);
        if (duplicateName)
        {
            return Result.Failure(TeamErrors.NameAlreadyExists);
        }

        var slug = team.Slug;
        if (!string.Equals(team.Name, name, StringComparison.Ordinal))
        {
            var baseSlug = _slugGenerator.GenerateSlug(name);
            slug = baseSlug;
            var suffix = 2;
            while (await _dbContext.Teams.IgnoreQueryFilters()
                       .AnyAsync(item => item.Id != team.Id && item.Slug == slug, cancellationToken))
            {
                slug = $"{baseSlug}-{suffix}";
                suffix++;
            }
        }

        if (command.TeamColor is { } color && !_allowedTeamColors.Contains(color))
        {
            return Result.Failure(TeamErrors.InvalidTeamColor);
        }

        var result = team.UpdateProfile(
            name,
            command.Description,
            city,
            command.Governorate,
            command.District,
            command.LogoUrl,
            null,
            command.IsRecruiting,
            command.IsOpenForChallenges,
            command.CallerPlayerId,
            _clock.UtcNow,
            command.IsPublic,
            slug,
            command.TeamColor,
            command.UpdateLogo,
            updateCover: false);

        if (!result.IsSuccess)
        {
            return Result.Failure(result.Error);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
