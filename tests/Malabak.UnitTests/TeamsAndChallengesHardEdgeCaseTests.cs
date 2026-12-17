using FluentAssertions;
using Malabak.Modules.Matches.Domain;
using Malabak.Modules.Teams.Domain;
using Malabak.SharedKernel.Time;
using Xunit;

namespace Malabak.UnitTests;

/// <summary>
/// Hard / boundary / state-machine / RBAC unit tests derived from
/// docs/testing/teams-and-challenges-hard-test-cases.md.
/// </summary>
public sealed class TeamsAndChallengesHardEdgeCaseTests
{
    private readonly FakeClock _clock = new(new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc));

    private Team CreateActiveTeam(Guid? captainId = null, string name = "AlAhly Street", string inviteCode = "INV001")
    {
        var result = Team.Create(
            Guid.NewGuid(),
            name: name,
            slug: $"slug-{Guid.NewGuid():N}"[..16],
            city: "Cairo",
            governorate: "Cairo",
            captainId: captainId ?? Guid.NewGuid(),
            inviteCode: inviteCode,
            nowUtc: _clock.UtcNow);
        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    // ---------- Teams: Roster Cap, Max Teams, Rejoin & RBAC ----------

    [Fact]
    public void JoinWithInviteCode_WhenPlayerAlreadyIn5ActiveTeams_ReturnsMaxPlayerTeamsExceeded()
    {
        var team = CreateActiveTeam();
        var playerId = Guid.NewGuid();

        var result = team.JoinWithInviteCode("INV001", playerId, _clock.UtcNow, activeTeamsCount: 5);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(TeamErrors.MaxPlayerTeamsExceeded);
    }

    [Fact]
    public void JoinWithInviteCode_WhenRosterReaches25Players_26thPlayerIsRejected()
    {
        var captainId = Guid.NewGuid();
        var team = CreateActiveTeam(captainId: captainId);

        // Captain is member #1; add 24 more to reach the 25-player cap.
        for (var i = 0; i < 24; i++)
        {
            var add = team.JoinWithInviteCode("INV001", Guid.NewGuid(), _clock.UtcNow);
            add.IsSuccess.Should().BeTrue();
        }

        var overCap = team.JoinWithInviteCode("INV001", Guid.NewGuid(), _clock.UtcNow);

        overCap.IsFailure.Should().BeTrue();
        overCap.Error.Should().Be(TeamErrors.TeamRosterFull);
    }

    [Fact]
    public void JoinWithInviteCode_WhenPlayerWasRemovedAndRejoinBlocked_ReturnsRemovedFromTeam()
    {
        var team = CreateActiveTeam();
        var playerId = Guid.NewGuid();

        var result = team.JoinWithInviteCode("INV001", playerId, _clock.UtcNow, activeTeamsCount: 0, rejoinBlocked: true);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(TeamErrors.RemovedFromTeam);
    }

    [Fact]
    public void Captain_CannotLeaveOrRemoveSelf_WithoutTransferringCaptaincy()
    {
        var captainId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var team = CreateActiveTeam(captainId: captainId);
        team.JoinWithInviteCode("INV001", memberId, _clock.UtcNow).IsSuccess.Should().BeTrue();
        team.UpdateMemberRole(memberId, TeamRole.ViceCaptain, captainId, _clock.UtcNow).IsSuccess.Should().BeTrue();

        var leaveResult = team.LeaveTeam(captainId, _clock.UtcNow);
        var selfRemoveResult = team.RemoveMember(captainId, captainId, _clock.UtcNow);
        var viceRemoveCaptainResult = team.RemoveMember(captainId, memberId, _clock.UtcNow);

        leaveResult.IsFailure.Should().BeTrue();
        leaveResult.Error.Should().Be(TeamErrors.SelfRemovalMustTransferCaptaincy);
        selfRemoveResult.IsFailure.Should().BeTrue();
        selfRemoveResult.Error.Should().Be(TeamErrors.SelfRemovalMustTransferCaptaincy);
        viceRemoveCaptainResult.IsFailure.Should().BeTrue();
        viceRemoveCaptainResult.Error.Should().Be(TeamErrors.CannotRemoveCaptain);
    }

    [Fact]
    public void RegularMember_CannotRotateInviteCodeOrUpdateMemberRole()
    {
        var captainId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var otherMemberId = Guid.NewGuid();
        var team = CreateActiveTeam(captainId: captainId);
        team.JoinWithInviteCode("INV001", memberId, _clock.UtcNow).IsSuccess.Should().BeTrue();
        team.JoinWithInviteCode("INV001", otherMemberId, _clock.UtcNow).IsSuccess.Should().BeTrue();

        var rotateResult = team.RotateInviteCode("NEW999", memberId, _clock.UtcNow);
        var roleResult = team.UpdateMemberRole(otherMemberId, TeamRole.ViceCaptain, memberId, _clock.UtcNow);

        rotateResult.IsFailure.Should().BeTrue();
        rotateResult.Error.Should().Be(TeamErrors.NotCaptainOrViceCaptain);
        roleResult.IsFailure.Should().BeTrue();
        roleResult.Error.Should().Be(TeamErrors.NotCaptain);
    }

    [Fact]
    public void UpdateTactics_NonMemberOrInvalidFormat_IsRejected()
    {
        var captainId = Guid.NewGuid();
        var outsiderId = Guid.NewGuid();
        var team = CreateActiveTeam(captainId: captainId);

        var nonMemberResult = team.UpdateTactics(5, "2-2-1", "[]", outsiderId, _clock.UtcNow);
        var invalidSideResult = team.UpdateTactics(6, "2-2-1", "[]", captainId, _clock.UtcNow);

        nonMemberResult.IsFailure.Should().BeTrue();
        nonMemberResult.Error.Should().Be(TeamErrors.PlayerNotInTeam);
        invalidSideResult.IsFailure.Should().BeTrue();
        invalidSideResult.Error.Should().Be(TeamErrors.InvalidTactics);
    }

    [Fact]
    public void CreateJoinRequest_WhenTeamNotRecruiting_ReturnsTeamNotRecruiting()
    {
        var captainId = Guid.NewGuid();
        var team = CreateActiveTeam(captainId: captainId);
        team.UpdateSettings(
            isPublic: true,
            isRecruiting: false,
            isOpenForChallenges: true,
            requestedByPlayerId: captainId,
            nowUtc: _clock.UtcNow).IsSuccess.Should().BeTrue();

        var result = team.CreateJoinRequest(Guid.NewGuid(), "Let me join", activeTeamsCount: 0, _clock.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(TeamErrors.TeamNotRecruiting);
    }

    // ---------- Challenges: Turn-Based State Machine & Boundaries ----------

    [Fact]
    public void TeamChallenge_CannotChallengeSelf_OrProposePastDate()
    {
        var teamId = Guid.NewGuid();
        var captainId = Guid.NewGuid();

        var selfChallenge = TeamChallenge.Create(
            Guid.NewGuid(), teamId, teamId, captainId, _clock.UtcNow.AddDays(1), _clock.UtcNow);
        var pastDate = TeamChallenge.Create(
            Guid.NewGuid(), teamId, Guid.NewGuid(), captainId, _clock.UtcNow.AddMinutes(-1), _clock.UtcNow);

        selfChallenge.IsFailure.Should().BeTrue();
        selfChallenge.Error.Should().Be(ChallengeErrors.CannotChallengeSelf);
        pastDate.IsFailure.Should().BeTrue();
        pastDate.Error.Should().Be(ChallengeErrors.DateInPast);
    }

    [Fact]
    public void TeamChallenge_TurnEnforcement_PreventsSameTeamRespondingTwice()
    {
        var teamA = Guid.NewGuid();
        var captainA = Guid.NewGuid();
        var teamB = Guid.NewGuid();
        var captainB = Guid.NewGuid();

        var challenge = TeamChallenge.Create(
            Guid.NewGuid(), teamA, teamB, captainA, _clock.UtcNow.AddDays(2), _clock.UtcNow).Value;

        // Team A cannot respond to its own challenge before Team B acts.
        var outOfTurnA = challenge.CounterPropose(teamA, captainA, _clock.UtcNow.AddDays(3), _clock.UtcNow);
        outOfTurnA.IsFailure.Should().BeTrue();
        outOfTurnA.Error.Should().Be(ChallengeErrors.NotYourTurn);

        // Team B counter-proposes -> turn flips to Team A.
        var counterB = challenge.CounterPropose(teamB, captainB, _clock.UtcNow.AddDays(3), _clock.UtcNow);
        counterB.IsSuccess.Should().BeTrue();

        // Now Team B cannot accept its own counter-offer.
        var acceptB = challenge.Accept(teamB, captainB, _clock.UtcNow);
        acceptB.IsFailure.Should().BeTrue();
        acceptB.Error.Should().Be(ChallengeErrors.NotYourTurn);

        // Team A accepts -> Accepted.
        var acceptA = challenge.Accept(teamA, captainA, _clock.UtcNow);
        acceptA.IsSuccess.Should().BeTrue();

        // Cancelling after acceptance is rejected.
        var cancelAfterAccept = challenge.Cancel(teamA, captainA, _clock.UtcNow);
        cancelAfterAccept.IsFailure.Should().BeTrue();
        cancelAfterAccept.Error.Should().Be(ChallengeErrors.InvalidStatus);
    }

    // ---------- Matches: Schedule, Score Bounds, 6h Window & Verification ----------

    [Theory]
    [InlineData(29)]
    [InlineData(241)]
    public void Match_Schedule_WithOutOfBoundsDuration_ReturnsInvalidDuration(int durationMinutes)
    {
        var result = Match.Schedule(
            challengeId: null,
            homeTeamId: Guid.NewGuid(),
            awayTeamId: Guid.NewGuid(),
            scheduledStartUtc: _clock.UtcNow.AddDays(1),
            durationMinutes: durationMinutes,
            pitchId: null,
            venueId: null,
            venueName: null,
            bookingId: null,
            notes: null,
            nowUtc: _clock.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MatchErrors.InvalidDuration);
    }

    [Theory]
    [InlineData(-1, 2)]
    [InlineData(2, 100)]
    public void Match_SubmitResult_WithInvalidScores_ReturnsInvalidScore(int homeScore, int awayScore)
    {
        var homeTeam = Guid.NewGuid();
        var awayTeam = Guid.NewGuid();
        var match = Match.Schedule(
            null, homeTeam, awayTeam, _clock.UtcNow.AddHours(-2), 60, null, null, null, Guid.NewGuid(), null, _clock.UtcNow.AddDays(-1)).Value;

        var result = match.SubmitResult(homeScore, awayScore, homeTeam, Guid.NewGuid(), _clock.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MatchErrors.InvalidScore);
    }

    [Fact]
    public void Match_SubmitResult_AfterSixHourWindow_ReturnsSubmissionExpired()
    {
        var homeTeam = Guid.NewGuid();
        var awayTeam = Guid.NewGuid();
        var start = _clock.UtcNow.AddHours(-8); // 60m match ended 7h ago (> 6h window)
        var match = Match.Schedule(
            null, homeTeam, awayTeam, start, 60, null, null, null, Guid.NewGuid(), null, start.AddDays(-1)).Value;

        var result = match.SubmitResult(3, 1, homeTeam, Guid.NewGuid(), _clock.UtcNow);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MatchErrors.SubmissionExpired);
    }

    [Fact]
    public void Match_VerifyResult_OwnTeamCannotVerify_OpposingTeamCanConfirm()
    {
        var homeTeam = Guid.NewGuid();
        var awayTeam = Guid.NewGuid();
        var start = _clock.UtcNow.AddHours(-2);
        var match = Match.Schedule(
            null, homeTeam, awayTeam, start, 60, null, null, null, Guid.NewGuid(), null, start.AddDays(-1)).Value;

        match.SubmitResult(4, 2, homeTeam, Guid.NewGuid(), _clock.UtcNow).IsSuccess.Should().BeTrue();

        var selfVerify = match.VerifyResult(MatchVerificationAction.Confirm, homeTeam, Guid.NewGuid(), null, _clock.UtcNow);
        selfVerify.IsFailure.Should().BeTrue();
        selfVerify.Error.Should().Be(MatchErrors.CannotVerifyOwnResult);

        var oppVerify = match.VerifyResult(MatchVerificationAction.Confirm, awayTeam, Guid.NewGuid(), null, _clock.UtcNow);
        oppVerify.IsSuccess.Should().BeTrue();
    }
}
