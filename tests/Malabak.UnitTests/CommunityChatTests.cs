using FluentAssertions;
using Malabak.Modules.Community;
using Malabak.Modules.Community.Application;
using Malabak.Modules.Community.Domain;
using Xunit;

namespace Malabak.UnitTests;

public sealed class CommunityChatTests
{
    [Fact]
    public void ChatOptions_ShouldDefaultToFifteenDayRetention()
    {
        var options = new ChatOptions();

        options.RetentionDays.Should().Be(15);
        options.RetentionBatchSize.Should().Be(500);
        options.Invoking(value => value.Validate()).Should().NotThrow();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    public void ChatOptions_ShouldRejectUnsafeRetention(int retentionDays)
    {
        var options = new ChatOptions { RetentionDays = retentionDays };

        options.Invoking(value => value.Validate())
            .Should()
            .Throw<InvalidOperationException>();
    }

    [Fact]
    public void ChatRoom_ShouldCreateExactlyOneTeamRoomIdentity()
    {
        var teamId = Guid.NewGuid();
        var room = ChatRoom.CreateTeam(Guid.NewGuid(), teamId, DateTime.UtcNow);

        room.Type.Should().Be(ChatRoomType.Team);
        room.TeamId.Should().Be(teamId);
        room.IsActive.Should().BeTrue();
    }

    [Fact]
    public void ChatRoom_ShouldRejectEmptyTeamId()
    {
        var action = () => ChatRoom.CreateTeam(Guid.NewGuid(), Guid.Empty, DateTime.UtcNow);

        action.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ChatMessage_ShouldTrimBodyAndKeepItActive()
    {
        var message = ChatMessage.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "  hello team  ",
            DateTime.UtcNow);

        message.Body.Should().Be("hello team");
        message.Status.Should().Be(ChatMessageStatus.Active);
        message.IsDeleted.Should().BeFalse();
    }

    [Fact]
    public void ChatMessage_ShouldRejectBlankOrOversizedBody()
    {
        var blank = () => ChatMessage.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), " ", DateTime.UtcNow);
        var oversized = () => ChatMessage.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            new string('x', ChatMessage.MaxBodyLength + 1),
            DateTime.UtcNow);

        blank.Should().Throw<ArgumentException>();
        oversized.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ChatMessage_ShouldSoftDeleteWithDeletedStatus()
    {
        var message = ChatMessage.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "message", DateTime.UtcNow);
        var deletedAt = DateTime.UtcNow.AddMinutes(1);

        message.MarkDeleted(deletedAt);

        message.Status.Should().Be(ChatMessageStatus.Deleted);
        message.IsDeleted.Should().BeTrue();
        message.DeletedAtUtc.Should().Be(deletedAt);
    }

    [Theory]
    [InlineData("hello team")]
    [InlineData("أهلاً يا فريق")]
    public void ChatModeration_ShouldAllowNormalText(string body)
    {
        ChatModerationService.ValidateAndNormalize(body).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("س ك س")]
    [InlineData("fuck")]
    public void ChatModeration_ShouldRejectLinksAndProhibitedContent(string body)
    {
        ChatModerationService.ValidateAndNormalize(body).Error.Code.Should().Be("Chat.MessageRejected");
    }

    [Fact]
    public void ChatModeration_ShouldAllowLinksForTheGlobalChatLinkPolicyToAuthorize()
    {
        ChatModerationService.ValidateAndNormalize("https://example.com").IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("ابعتوا اللينك https://malabak.app/register")]
    [InlineData("www.malabak.app/register")]
    [InlineData("example.com")]
    [InlineData("https://maps.google.com/?q=Alexandria")]
    public void GlobalChatLinkPolicy_ShouldIdentifyLinks(string body)
    {
        ChatLinkDetector.ContainsLink(body).Should().BeTrue();
    }

    [Theory]
    [InlineData("محتاج ملعب قريب من سموحة")]
    [InlineData("تواصلوا على osama@example.com من فضلكم")]
    [InlineData("مباراة 5-3 الساعة 7:00")]
    public void GlobalChatLinkPolicy_ShouldNotIdentifyOrdinaryTextOrEmail(string body)
    {
        ChatLinkDetector.ContainsLink(body).Should().BeFalse();
    }

    [Fact]
    public void GlobalChatLinkPolicy_AllowsLinksOnlyForVerifiedMembersInGlobalRoom()
    {
        ChatLinkPolicy.Validate(isGlobalRoom: true, isVerifiedMember: false, "https://malabak.app")
            .Should().Be(ChatErrors.LinksRequireVerifiedMember);
        ChatLinkPolicy.Validate(isGlobalRoom: true, isVerifiedMember: true, "https://malabak.app")
            .Should().BeNull();
        ChatLinkPolicy.Validate(isGlobalRoom: false, isVerifiedMember: true, "https://malabak.app")
            .Should().Be(ChatErrors.MessageRejected);
        ChatLinkPolicy.Validate(isGlobalRoom: false, isVerifiedMember: false, "رسالة عادية")
            .Should().BeNull();
    }
}
