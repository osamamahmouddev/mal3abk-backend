using Malabak.Modules.Notifications.Domain.Campaigns;
using Malabak.Modules.Notifications.Infrastructure;
using Malabak.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Malabak.Modules.Notifications.Application.Campaigns;

public sealed class DefaultCampaignSeeder(NotificationsDbContext db, IClock clock)
{
    public static readonly Guid DefaultId = new("81c82e6c-53d5-4bd6-bcd3-000000000001");
    public async Task SeedAsync(CancellationToken ct)
    {
        if (await db.Campaigns.AnyAsync(c => c.Id == DefaultId, ct)) return;
        var campaign = NotificationCampaign.Create(DefaultId, clock.UtcNow);
        var messages = new (string TitleAr, string BodyAr, string TitleEn, string BodyEn, CampaignDestination Destination)[]
        {
            ("مين جاي التقسيمة؟ ⚽", "نظّم تقسيمة مع فريقك، اعرف مين جاي، ووزّع اللاعبين على مجموعتين قبل النزول.", "Who's joining the game?", "Organize an internal game, confirm attendance and split your team into two sides.", CampaignDestination.Teams),
            ("ماتش الأسبوع محتاج يتظبط ⚽", "اتفقوا على الميعاد وابدأوا بتجميع الفريق. افتح ملعبك وخطّط للماتش الجاي.", "Plan this week's game", "Choose a time, gather your team and plan your next game on Malabak.", CampaignDestination.Teams),
            ("فريقكم جاهز لتحدّي؟ 🔥", "اختاروا فريق تتحدّوه وحددوا ميعاد يناسبكم. التحدّي الجاي يبدأ من ملعبك.", "Ready for a challenge?", "Find a team to challenge and suggest a time that works for you.", CampaignDestination.Teams),
            ("لسه بتلفّ على ملعب؟ 📍", "شوف الملاعب وقارن التفاصيل والأسعار، واختاروا المكان المناسب للماتش.", "Find a pitch for your game", "Explore pitches, compare details and prices, and pick the right venue for your game.", CampaignDestination.Explore),
            ("لمّ الشلة على ماتش ⚽", "ابعت كود دعوة فريقك لأصحابك، وخلّوا تنظيم الماتشات أسهل من كل مرة.", "Bring your friends together", "Share your team invite code with friends and make organizing your next game easier.", CampaignDestination.Teams),
            ("هتلعبوا خمسة ولا سبعة؟ 🏃", "نظّم تقسيمة بعدد اللاعبين المناسب، واعرف مين جاي ومين لسه ما ردّش.", "Five-a-side or seven-a-side?", "Set up your internal game and see who is coming and who still needs to respond.", CampaignDestination.Teams),
            ("جاهز تغيّر المنافس؟ 💪", "افتح التحديات وشوفوا مين ممكن تلعبوا قدامه المرة دي.", "Meet your next opponent", "Explore team challenges and plan a game against a different team.", CampaignDestination.Teams),
            ("التشكيلة دي محتاجة كابتن 🧠", "رتّب تشكيل فريقك وحدد مكان كل لاعب قبل الماتش الجاي.", "Get your lineup ready", "Organize your team's lineup and choose each player's position before the next game.", CampaignDestination.Teams)
        };
        foreach (var m in messages) campaign.SaveMessage(null, m.TitleAr, m.BodyAr, m.TitleEn, m.BodyEn, m.Destination, clock.UtcNow);
        campaign.Configure("رسالة ملعبك اليومية", CampaignFrequency.Daily, 19 * 60, 0, null, true, clock.UtcNow, clock.CairoTimeZone);
        db.Campaigns.Add(campaign);
        await db.SaveChangesAsync(ct);
    }
}
