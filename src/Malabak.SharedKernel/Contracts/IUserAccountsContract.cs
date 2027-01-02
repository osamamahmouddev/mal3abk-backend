namespace Malabak.SharedKernel.Contracts;

/// <summary>Identity-module operations other modules need, without touching Identity's entities or DbContext.</summary>
public interface IUserAccountsContract
{
    /// <summary>E.164 form of an Egyptian phone number, or null when it isn't valid.</summary>
    string? NormalizePhone(string phoneNumber);

    /// <summary>True when the user's verified email or phone equals the given one (invitations are bound to an identity).</summary>
    Task<bool> MatchesContactAsync(Guid userId, string? email, string? normalizedPhone, CancellationToken cancellationToken = default);

    /// <summary>Display names for the given users (deleted or unknown users are left out), e.g. for a venue's staff list.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetFullNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default);

    /// <summary>Returns only active accounts explicitly verified by platform administrators as Mal3abk members.</summary>
    Task<IReadOnlySet<Guid>> GetVerifiedMalabakMemberIdsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>());

    /// <summary>Basic account summaries (name, phone, email) for the given users.</summary>
    Task<IReadOnlyDictionary<Guid, UserAccountSummary>> GetSummariesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, UserAccountSummary>>(new Dictionary<Guid, UserAccountSummary>());

    /// <summary>Privacy-safe public profile fields for player-facing cards and rosters.</summary>
    Task<IReadOnlyDictionary<Guid, PublicUserProfileSummary>> GetPublicProfilesAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, PublicUserProfileSummary>>(
            new Dictionary<Guid, PublicUserProfileSummary>());

    /// <summary>Privacy-safe name/avatar search used when a captain invites an existing player.</summary>
    Task<IReadOnlyList<PublicPlayerSearchResult>> SearchPlayersAsync(
        string query, Guid excludeUserId, int limit = 20, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PublicPlayerSearchResult>>([]);

    /// <summary>Verified E.164 phone numbers for explicitly selected transactional recipients.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetVerifiedPhonesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

    /// <summary>Bounded active-account page with the latest marketing decision; null means never recorded.</summary>
    Task<IReadOnlyList<NotificationAudienceMember>> GetNotificationAudiencePageAsync(Guid? after, int limit, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<NotificationAudienceMember>>([]);

    /// <summary>Latest explicit marketing decision; a withdrawal overrides channel preferences.</summary>
    Task<bool?> GetMarketingConsentAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<bool?>(null);

    Task GrantRoleAsync(Guid userId, string role, CancellationToken cancellationToken = default);

    /// <summary>Sends the staff invitation link (email when given, otherwise SMS). The raw token is never logged.</summary>
    Task SendStaffInvitationAsync(string? email, string? normalizedPhone, string venueName, string role, string rawToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a password account for someone joining a venue's staff from an invitation (not a venue owner). The contact the
    /// invitation went to counts as verified because the invitee holds its link; any other contact given stays unverified.
    /// </summary>
    Task<Result<Guid>> CreateInvitedStaffAccountAsync(InvitedStaffAccount account, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<Guid>(new Error("Identity.RegistrationFailed", "Accounts can't be created here.")));
}

/// <param name="NormalizedPhone">E.164 phone; every account needs one.</param>
public sealed record InvitedStaffAccount(
    string FullName, string NormalizedPhone, string? Email, string Password, bool PhoneVerified, bool EmailVerified)
{
    public override string ToString() => $"{nameof(InvitedStaffAccount)} {{ PhoneVerified = {PhoneVerified}, EmailVerified = {EmailVerified} }}";
}

public sealed record UserAccountSummary(Guid Id, string FullName, string? MaskedPhone, string? Email);

public sealed record PublicUserProfileSummary(Guid Id, string FullName, string? AvatarUrl);

public sealed record PublicPlayerSearchResult(Guid Id, string FullName, string? AvatarUrl, string? City);

public sealed record NotificationAudienceMember(Guid UserId, bool IsPlayer, bool? MarketingConsent);
