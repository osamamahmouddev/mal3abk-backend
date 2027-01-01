using Malabak.SharedKernel;

namespace Malabak.Modules.Teams.Domain;

public static class TeamErrors
{
    public static readonly Error NotFound = Error.NotFound("Team.NotFound", "The team was not found.");
    public static readonly Error Suspended = Error.Conflict("Team.Suspended", "This team is suspended by Malabak and cannot do this right now.");
    public static readonly Error SlugAlreadyExists = Error.Conflict("Team.SlugAlreadyExists", "A team with this slug already exists.");
    public static readonly Error NameAlreadyExists = Error.Conflict("Team.NameAlreadyExists", "A team with this name already exists in this city.");
    public static readonly Error InvalidName = Error.Validation("Team.InvalidName", "The team name is invalid.");
    public static readonly Error InvalidLocation = Error.Validation("Team.InvalidLocation", "City and governorate are required.");
    public static readonly Error InvalidTeamColor = Error.Validation("Team.InvalidColor", "The team color must be a valid hex color.");
    public static readonly Error InvalidAgeRange = Error.Validation("Team.InvalidAgeRange", "The preferred age range is invalid.");
    public static readonly Error PlayerAlreadyInTeam = Error.Conflict("Team.PlayerAlreadyInTeam", "The player is already a member of this team.");
    public static readonly Error PlayerNotInTeam = Error.NotFound("Team.PlayerNotInTeam", "The player is not a member of this team.");
    public static readonly Error MemberNotFound = Error.NotFound("Team.MemberNotFound", "The team member was not found.");
    public static readonly Error NotCaptain = Error.Forbidden("Team.NotCaptain", "Only the team captain is authorized to perform this action.");
    public static readonly Error NotCaptainOrViceCaptain = Error.Forbidden("Team.NotCaptainOrViceCaptain", "Only the captain or vice-captain is authorized to perform this action.");
    public static readonly Error NotAuthorizedToManageRoster = Error.Forbidden("Team.NotAuthorizedToManageRoster", "You are not authorized to modify this member's roster status.");
    public static readonly Error CannotRemoveCaptain = Error.Conflict("Team.CannotRemoveCaptain", "The team captain cannot be removed from the team. Transfer captaincy first.");
    public static readonly Error SelfRemovalMustTransferCaptaincy = Error.Conflict("Team.SelfRemovalMustTransferCaptaincy", "As the captain, you must transfer captaincy to another member before leaving the team.");
    public static readonly Error CannotChangeCaptainRole = Error.Conflict("Team.CannotChangeCaptainRole", "Captain role cannot be modified directly. Use captaincy transfer.");
    public static readonly Error InvalidInviteCode = Error.Validation("Team.InvalidInviteCode", "The invite code is invalid or does not match any active team.");
    public static readonly Error InviteCodeExpired = Error.Conflict("Team.InviteCodeExpired", "This team invite code has expired. Please request a new invite.");
    public static readonly Error CannotTransferToSelf = Error.Validation("Team.CannotTransferToSelf", "Cannot transfer captaincy to yourself.");
    public static readonly Error CaptaincyOfferAlreadyPending = Error.Conflict("Team.CaptaincyOfferAlreadyPending", "A captaincy offer is already pending for this team.");
    public static readonly Error CaptaincyOfferExpired = Error.Conflict("Team.CaptaincyOfferExpired", "This captaincy offer is no longer pending.");
    public static readonly Error CaptaincyOfferNotRecipient = Error.Forbidden("Team.CaptaincyOfferNotRecipient", "Only the receiving member can respond to this offer.");
    public static readonly Error TeamNotRecruiting = Error.Conflict("Team.NotRecruiting", "This team is currently not accepting new join requests.");
    public static readonly Error TeamRosterFull = Error.Conflict("Team.RosterFull", "The team roster has reached its maximum capacity of 25 players.");
    public static readonly Error MaxPlayerTeamsExceeded = Error.Conflict("Team.MaxPlayerTeamsExceeded", "You have reached the maximum allowed limit of 5 active teams.");
    public static readonly Error DuplicateJoinRequest = Error.Conflict("Team.DuplicateJoinRequest", "You already have a pending join request for this team.");
    public static readonly Error JoinRequestNotFound = Error.NotFound("Team.JoinRequestNotFound", "The join request was not found.");
    public static readonly Error JoinRequestAlreadyHandled = Error.Conflict("Team.JoinRequestAlreadyHandled", "This join request has already been reviewed.");
    public static readonly Error RemovedFromTeam = Error.Forbidden("Team.RemovedFromTeam", "A team leader removed you from this team. Ask them to invite you again or send a join request.");
    public static readonly Error InvalidRole = Error.Validation("Team.InvalidRole", "Only ViceCaptain (2) or Member (3) can be assigned. Use captaincy transfer to change the captain.");
    public static readonly Error InviteCodeUnavailable = Error.Conflict("Team.InviteCodeUnavailable", "Could not generate a unique invite code. Please try again.");
    public static readonly Error InvitationNotForPlayer = Error.Forbidden("Team.InvitationNotForPlayer", "This invitation was issued to another player.");
    public static readonly Error InvitationExpired = Error.Conflict("Team.InvitationExpired", "This invitation has expired. Ask the captain to send a new one.");
    public static readonly Error InvitationAlreadyHandled = Error.Conflict("Team.InvitationAlreadyHandled", "This invitation is no longer pending.");
    public static readonly Error InvitationNotFound = Error.NotFound("Team.InvitationNotFound", "The invitation was not found.");
    public static readonly Error InvalidTactics = Error.Validation("Team.InvalidTactics", "The team formation is invalid.");
    public static readonly Error TacticsPlayerNotMember = Error.Validation("Team.TacticsPlayerNotMember", "Every player in the formation must be an active team member.");
    public static readonly Error CannotFollowSelf = Error.Validation("Team.CannotFollowSelf", "A team cannot follow itself.");
    public static readonly Error TeamStoryNotFound = Error.NotFound("Team.StoryNotFound", "The team story was not found or has expired.");
    public static readonly Error TeamStoryMediaAlreadyUsed = Error.Conflict("Team.StoryMediaAlreadyUsed", "This media is already attached to an active story.");
}
