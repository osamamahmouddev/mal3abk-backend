using Malabak.SharedKernel.Contracts;

namespace Malabak.Modules.Notifications.Domain;

public sealed record NotificationTemplate(
    NotificationCategory Category,
    string TitleAr,
    string BodyAr,
    string TitleEn,
    string BodyEn,
    Func<IReadOnlyDictionary<string, string>, string?> DeepLink);

/// <summary>Builds app deep links (malabak://…) from notification data.</summary>
public static class DeepLinks
{
    public static string Booking(string bookingId) => $"malabak://booking/{Uri.EscapeDataString(bookingId)}";
    public static string Venue(string venueId) => $"malabak://venue/{Uri.EscapeDataString(venueId)}";
    public static string VenueManage(string venueId) => $"malabak://venue-manager/venue/{Uri.EscapeDataString(venueId)}";
    public static string Team(string teamId) => $"malabak://team/{Uri.EscapeDataString(teamId)}";
    public static string TeamJoin(string inviteCode) => $"malabak://join/{Uri.EscapeDataString(inviteCode)}";
    public static string InternalGame(string gameId) => $"malabak://internal-game/{Uri.EscapeDataString(gameId)}";
    public static string Match(string matchId) => $"malabak://match/{Uri.EscapeDataString(matchId)}";
    public static string Challenge(string challengeId) => $"malabak://challenge/{Uri.EscapeDataString(challengeId)}";
    public const string SecuritySettings = "malabak://settings/security";
    public const string Billing = "malabak://venue-manager/billing";
    public static string SupportTicket(string ticketId) => $"malabak://support/tickets/{Uri.EscapeDataString(ticketId)}";

    internal static string? From(IReadOnlyDictionary<string, string> data, string key, Func<string, string> build) =>
        data.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? build(value) : null;
}

/// <summary>Arabic (primary) and English templates; placeholders are {name} keys from the notification data.</summary>
public static class NotificationCatalog
{
    private static readonly IReadOnlyDictionary<string, NotificationTemplate> _templates = new Dictionary<string, NotificationTemplate>(StringComparer.Ordinal)
    {
        [NotificationTypes.MarketingCampaign] = new(NotificationCategory.Marketing,
            "{titleAr}", "{bodyAr}", "{titleEn}", "{bodyEn}",
            d => d.GetValueOrDefault("destination") switch { "1" => "malabak://explore", "2" => "malabak://teams", _ => "malabak://home" }),
        [NotificationTypes.InternalGameChanged] = new(NotificationCategory.Teams,
            "تحديث تقسيمة داخلية", "{title}: {actionAr}",
            "Internal game update", "{title}: {actionEn}",
            d => DeepLinks.From(d, "internalGameId", DeepLinks.InternalGame)),
        [NotificationTypes.InternalGameReminder] = new(NotificationCategory.Teams,
            "أكد حضورك للتقسيمة", "مهلة الرد على {title} هتنتهي قريب. أكد حضورك.",
            "Confirm your attendance", "The RSVP deadline for {title} is approaching. Confirm your attendance.",
            d => DeepLinks.From(d, "internalGameId", DeepLinks.InternalGame)),
        [NotificationTypes.BookingConfirmed] = new(NotificationCategory.Bookings,
            "تم تأكيد حجزك", "تم تأكيد حجزك في {venueName} يوم {date}.",
            "Booking confirmed", "Your booking at {venueName} on {date} is confirmed.",
            d => DeepLinks.From(d, "bookingId", DeepLinks.Booking)),
        [NotificationTypes.BookingRejected] = new(NotificationCategory.Bookings,
            "تم رفض الحجز", "رفض {venueName} حجزك. السبب: {reason}",
            "Booking rejected", "{venueName} rejected your booking. Reason: {reason}",
            d => DeepLinks.From(d, "bookingId", DeepLinks.Booking)),
        [NotificationTypes.BookingExpired] = new(NotificationCategory.Bookings,
            "انتهت مهلة الحجز", "انتهت مهلة رفع إيصال الدفع لحجزك في {venueName}.",
            "Booking expired", "The payment window for your booking at {venueName} has ended.",
            d => DeepLinks.From(d, "bookingId", DeepLinks.Booking)),
        [NotificationTypes.PaymentProofSubmitted] = new(NotificationCategory.Payments,
            "إيصال دفع جديد", "تم رفع إيصال دفع لحجز في {venueName} وينتظر المراجعة.",
            "New payment proof", "A payment proof for a booking at {venueName} is waiting for review.",
            d => DeepLinks.From(d, "bookingId", DeepLinks.Booking)),
        [NotificationTypes.VenuePayoutRecorded] = new(NotificationCategory.Payments,
            "حوّلنالك فلوسك", "حوّلنالك {amount} ج.م من عرابين حجوزات {venueName}. رقم التحويل: {reference}",
            "Payout sent", "We sent you EGP {amount} from the deposits of bookings at {venueName}. Transfer reference: {reference}",
            d => DeepLinks.From(d, "venueId", DeepLinks.VenueManage)),
        [NotificationTypes.BookingReminder24h] = new(NotificationCategory.Bookings,
            "تذكير بحجزك غدًا", "حجزك في {venueName} يوم {date}. نراك في الملعب!",
            "Your booking is tomorrow", "Your booking at {venueName} is on {date}. See you on the pitch!",
            d => DeepLinks.From(d, "bookingId", DeepLinks.Booking)),
        [NotificationTypes.BookingReminder2h] = new(NotificationCategory.Bookings,
            "حجزك بعد ساعتين", "يبدأ حجزك في {venueName} يوم {date} بعد ساعتين تقريبًا.",
            "Your booking starts in 2 hours", "Your booking at {venueName} on {date} starts in about 2 hours.",
            d => DeepLinks.From(d, "bookingId", DeepLinks.Booking)),
        [NotificationTypes.DepositUploadReminder] = new(NotificationCategory.Payments,
            "ارفع العربون لتأكيد الحجز", "لسه ما رفعتش صورة العربون لحجزك في {venueName}. ارفعها خلال مهلة الحجز عشان يفضل الحجز قائمًا.",
            "Upload your deposit", "Your deposit proof for {venueName} has not been uploaded yet. Upload it before the payment window ends.",
            d => DeepLinks.From(d, "bookingId", DeepLinks.Booking)),
        [NotificationTypes.VenueApproved] = new(NotificationCategory.Venues,
            "تمت الموافقة على ملعبك", "تمت الموافقة على {venueName}. يمكنك نشره الآن ليظهر للاعبين.",
            "Venue approved", "{venueName} was approved. Publish it to make it visible to players.",
            d => DeepLinks.From(d, "venueId", DeepLinks.VenueManage)),
        [NotificationTypes.VenueRejected] = new(NotificationCategory.Venues,
            "لم تتم الموافقة على ملعبك", "لم تتم الموافقة على {venueName}. السبب: {reason}",
            "Venue not approved", "{venueName} wasn't approved. Reason: {reason}",
            d => DeepLinks.From(d, "venueId", DeepLinks.VenueManage)),
        [NotificationTypes.VenueSuspended] = new(NotificationCategory.Venues,
            "تم إيقاف ملعبك مؤقتاً", "تم إيقاف {venueName} ولن يظهر للاعبين. السبب: {reason}",
            "Venue suspended", "{venueName} was suspended and is hidden from players. Reason: {reason}",
            d => DeepLinks.From(d, "venueId", DeepLinks.VenueManage)),
        [NotificationTypes.VenueReactivated] = new(NotificationCategory.Venues,
            "تمت إعادة تفعيل ملعبك", "تمت إعادة تفعيل {venueName}.",
            "Venue reactivated", "{venueName} is active again.",
            d => DeepLinks.From(d, "venueId", DeepLinks.VenueManage)),
        [NotificationTypes.VenueOwnershipReceived] = new(NotificationCategory.Venues,
            "أصبحت مالك ملعب", "تم نقل ملكية {venueName} إلى حسابك.",
            "You now own a venue", "Ownership of {venueName} was moved to your account.",
            d => DeepLinks.From(d, "venueId", DeepLinks.VenueManage)),
        [NotificationTypes.VenueInfoRequested] = new(NotificationCategory.Venues,
            "مطلوب استكمال بيانات الملعب", "طلب استكمال بيانات {venueName}: {message}",
            "Additional information needed", "Additional information needed for {venueName}: {message}",
            d => DeepLinks.From(d, "venueId", DeepLinks.VenueManage)),
        [NotificationTypes.StaffInvitationAccepted] = new(NotificationCategory.Venues,
            "انضم موظف جديد", "انضم موظف جديد إلى {venueName} بدور {role}.",
            "New staff member", "A new staff member joined {venueName} as {role}.",
            d => DeepLinks.From(d, "venueId", DeepLinks.VenueManage)),
        [NotificationTypes.ImpersonationStarted] = new(NotificationCategory.Security,
            "دخل فريق الدعم على حسابك", "دخل أحد أفراد فريق دعم ملعبك على حسابك للمساعدة. السبب: {reason}. لو مش انت اللي طلبت ده تواصل معنا.",
            "Support accessed your account", "A Malabak support agent signed in to your account to help. Reason: {reason}. Contact us if you did not ask for this.",
            _ => DeepLinks.SecuritySettings),
        [NotificationTypes.NewDeviceSignIn] = new(NotificationCategory.Security,
            "تسجيل دخول من جهاز جديد", "تم تسجيل الدخول إلى حسابك من {device}. إذا لم تكن أنت، سجّل الخروج من كل الأجهزة.",
            "New device sign-in", "Your account was signed in from {device}. If this wasn't you, sign out all devices.",
            _ => DeepLinks.SecuritySettings),
        [NotificationTypes.TeamInvitationReceived] = new(NotificationCategory.Teams,
            "دعوة للانضمام إلى فريق", "تمت دعوتك للانضمام إلى فريق {teamName}. كود الدعوة: {inviteCode}",
            "Team invitation", "You have been invited to join {teamName}. Invite code: {inviteCode}",
            d => DeepLinks.From(d, "inviteCode", DeepLinks.TeamJoin) ?? DeepLinks.From(d, "teamId", DeepLinks.Team)),
        [NotificationTypes.TeamCaptaincyOffered] = new(NotificationCategory.Teams,
            "عرض كابتنية جديد", "عرض عليك كابتن فريق {teamName} نقل الكابتنية إليك. وافق أو ارفض العرض خلال ٤٨ ساعة.",
            "Captaincy offer", "The captain of {teamName} offered to hand captaincy to you. Accept or decline within 48 hours.",
            d => DeepLinks.From(d, "teamId", DeepLinks.Team)),
        [NotificationTypes.TeamCaptaincyAccepted] = new(NotificationCategory.Teams,
            "تم قبول نقل الكابتنية", "تم قبول نقل الكابتنية في فريق {teamName}.",
            "Captaincy accepted", "The captaincy transfer in {teamName} was accepted.",
            d => DeepLinks.From(d, "teamId", DeepLinks.Team)),
        [NotificationTypes.TeamCaptaincyDeclined] = new(NotificationCategory.Teams,
            "تم رفض عرض الكابتنية", "تم رفض عرض نقل الكابتنية في فريق {teamName}.",
            "Captaincy declined", "The captaincy offer in {teamName} was declined.",
            d => DeepLinks.From(d, "teamId", DeepLinks.Team)),
        [NotificationTypes.ChatMention] = new(NotificationCategory.Teams,
            "تم ذكرك في الشات", "ذكرك {senderName} في شات الفريق.",
            "You were mentioned", "{senderName} mentioned you in the team chat.",
            d => DeepLinks.From(d, "teamId", DeepLinks.Team)),
        [NotificationTypes.ChatReply] = new(NotificationCategory.Teams,
            "رد جديد على رسالتك", "رد {senderName} على رسالتك في شات الفريق.",
            "New reply", "{senderName} replied to your team chat message.",
            d => DeepLinks.From(d, "teamId", DeepLinks.Team)),
        [NotificationTypes.TeamChallengeReceived] = new(NotificationCategory.Teams,
            "تحدي جديد", "فريق {teamName} يتحداك!",
            "New challenge", "{teamName} challenged your team!",
            d => DeepLinks.From(d, "challengeId", DeepLinks.Challenge) ?? DeepLinks.From(d, "teamId", DeepLinks.Team)),
        [NotificationTypes.TeamChallengeAccepted] = new(NotificationCategory.Teams,
            "تم قبول التحدي!", "تم قبول التحدي من فريق {teamName} ضد {opponentTeam} يوم {matchDate} لمدة {duration} دقيقة. الملعب: {venueName}. برجاء حجز الملعب قبل الموعد بساعة حتى لا يُلغى التحدي.",
            "Challenge accepted!", "{teamName} accepted the challenge against {opponentTeam} on {matchDate} for {duration} minutes. Venue: {venueName}. Please book the venue at least one hour before kick-off or the challenge will be cancelled.",
            d => DeepLinks.From(d, "matchId", DeepLinks.Match) ?? DeepLinks.From(d, "teamId", DeepLinks.Team)),
        [NotificationTypes.TeamChallengeDeclined] = new(NotificationCategory.Teams,
            "تم رفض التحدي", "اعتذر فريق {teamName} عن قبول التحدي. السبب: {reason}",
            "Challenge declined", "{teamName} declined your challenge. Reason: {reason}",
            d => DeepLinks.From(d, "teamId", DeepLinks.Team)),
        [NotificationTypes.TeamChallengeCountered] = new(NotificationCategory.Teams,
            "موعد بديل للتحدي", "اقترح فريق {teamName} موعداً بديلاً للتحدي يوم {newDate}.",
            "Challenge counter-proposal", "{teamName} proposed an alternative time for the challenge on {newDate}.",
            d => DeepLinks.From(d, "challengeId", DeepLinks.Challenge) ?? DeepLinks.From(d, "teamId", DeepLinks.Team)),
        [NotificationTypes.TeamChallengeCancelled] = new(NotificationCategory.Teams,
            "تم إلغاء التحدي", "ألغى فريق {teamName} التحدي.",
            "Challenge cancelled", "{teamName} cancelled the challenge.",
            d => DeepLinks.From(d, "challengeId", DeepLinks.Challenge) ?? DeepLinks.From(d, "teamId", DeepLinks.Team)),
        [NotificationTypes.TeamRankingUpdated] = new(NotificationCategory.Teams,
            "تحديث تصنيف الفريق", "تم تحديث تصنيف فريقك {teamName} ليصبح {newRating} نقطة.",
            "Team ranking updated", "Your team {teamName} rating was updated to {newRating} pts.",
            d => DeepLinks.From(d, "teamId", DeepLinks.Team)),
        [NotificationTypes.MatchBookingReminder] = new(NotificationCategory.Teams,
            "الملعب لسه ما اتحجزش", "مباراتكم مع {opponentTeam} يوم {matchDate} والملعب لسه ما اتحجزش. احجزوه دلوقتي، وإلا هتتلغي قبل ميعادها بساعة.",
            "Pitch not booked yet", "Your match with {opponentTeam} on {matchDate} has no booked pitch yet. Book it now or it is called off an hour before kick-off.",
            d => DeepLinks.From(d, "matchId", DeepLinks.Match)),
        [NotificationTypes.MatchSlotTaken] = new(NotificationCategory.Teams,
            "الساعة مبقتش متاحة", "ساعة مباراتكم مع {opponentTeam} يوم {matchDate} اتحجزت في {venueName}. اختاروا ساعة تانية متاحة.",
            "That hour is gone", "The hour of your match with {opponentTeam} on {matchDate} was booked at {venueName}. Pick another free hour.",
            d => DeepLinks.From(d, "matchId", DeepLinks.Match)),
        [NotificationTypes.MatchCancelledNotBooked] = new(NotificationCategory.Teams,
            "المباراة اتلغت", "مباراتكم مع {opponentTeam} يوم {matchDate} اتلغت لأن الملعب ما اتحجزش قبل ميعادها بساعة.",
            "Match called off", "Your match with {opponentTeam} on {matchDate} was called off because the pitch was not booked an hour before kick-off.",
            d => DeepLinks.From(d, "matchId", DeepLinks.Match)),
        [NotificationTypes.MatchScheduled] = new(NotificationCategory.Teams,
            "مباراة جديدة مجدولة", "تم تحديد موعد مباراة جديدة لفريقك يوم {matchDate}.",
            "Match scheduled", "A new match has been scheduled for your team on {matchDate}.",
            d => DeepLinks.From(d, "matchId", DeepLinks.Match)),
        [NotificationTypes.MatchCancelled] = new(NotificationCategory.Teams,
            "تم إلغاء المباراة", "اعتذر فريق {teamName} عن المباراة المجدولة. السبب: {reason}",
            "Match cancelled", "Team {teamName} cancelled the scheduled match. Reason: {reason}",
            d => DeepLinks.From(d, "matchId", DeepLinks.Match)),
        [NotificationTypes.MatchVenueBooked] = new(NotificationCategory.Teams,
            "تم حجز الملعب", "أكد فريق {teamName} حجز ملعب {venueName} لمباراة {matchDate}.",
            "Pitch booked", "{teamName} confirmed the booking at {venueName} for the match on {matchDate}.",
            d => DeepLinks.From(d, "matchId", DeepLinks.Match)),
        [NotificationTypes.MatchVenueBookingReopened] = new(NotificationCategory.Teams,
            "الملعب بحاجة لحجز جديد", "أفاد فريق {teamName} بإلغاء حجز ملعب {venueName} لمباراة {matchDate}. برجاء الاتفاق على حجز جديد.",
            "Pitch booking cancelled", "{teamName} said the booking at {venueName} for the match on {matchDate} fell through. Please rebook.",
            d => DeepLinks.From(d, "matchId", DeepLinks.Match)),
        [NotificationTypes.MatchResultSubmitted] = new(NotificationCategory.Teams,
            "نتيجة مباراة بحاجة للتأكيد", "قام كابتن فريق {submittingTeam} بإدخال نتيجة المباراة ({score}). برجاء التأكيد أو الاعتراض.",
            "Match result submitted", "Captain of {submittingTeam} submitted match score ({score}). Please confirm or dispute.",
            d => DeepLinks.From(d, "matchId", DeepLinks.Match)),
        [NotificationTypes.MatchResultConfirmed] = new(NotificationCategory.Teams,
            "تم تأكيد نتيجة المباراة", "تم تأكيد نتيجة مباراتكم ({score}) رسمياً.",
            "Match result confirmed", "Your match result ({score}) has been officially confirmed.",
            d => DeepLinks.From(d, "matchId", DeepLinks.Match)),
        [NotificationTypes.MatchResultDisputed] = new(NotificationCategory.Teams,
            "تم الاعتراض على نتيجة المباراة", "قام كابتن فريق {disputingTeam} بالاعتراض على نتيجة المباراة وتم تحويلها للمراجعة.",
            "Match result disputed", "{disputingTeam} disputed the match result and it has been routed to moderation.",
            d => DeepLinks.From(d, "matchId", DeepLinks.Match)),
        [NotificationTypes.MatchDisputeResolved] = new(NotificationCategory.Teams,
            "تم الفصل في نتيجة المباراة المتنازع عليها", "تم الفصل في النزاع حول مباراتكم بواسطة إدارة المنصة: {decision}",
            "Match dispute resolved", "The dispute regarding your match has been resolved by platform administration: {decision}",
            d => DeepLinks.From(d, "matchId", DeepLinks.Match)),
        [NotificationTypes.TeamSuspended] = new(NotificationCategory.Teams,
            "تم إيقاف فريقك", "تم إيقاف {teamName} مؤقتاً. السبب: {reason}",
            "Team suspended", "{teamName} was suspended. Reason: {reason}",
            d => DeepLinks.From(d, "teamId", DeepLinks.Team)),
        [NotificationTypes.TeamReactivated] = new(NotificationCategory.Teams,
            "تمت إعادة تفعيل فريقك", "تمت إعادة تفعيل {teamName}.",
            "Team reactivated", "{teamName} is active again.",
            d => DeepLinks.From(d, "teamId", DeepLinks.Team)),
        [NotificationTypes.MatchResultCorrected] = new(NotificationCategory.Teams,
            "تم تصحيح نتيجة مباراة", "صححت إدارة المنصة نتيجة مباراتكم إلى {score}. السبب: {reason}",
            "Match result corrected", "Platform administration corrected your match result to {score}. Reason: {reason}",
            d => DeepLinks.From(d, "matchId", DeepLinks.Match)),
        [NotificationTypes.SubscriptionExpiring] = new(NotificationCategory.Payments,
            "اشتراكك قرب يخلص", "اشتراك باقة {planName} بينتهي يوم {endDate}. جدّده عشان تقدر تضيف ملاعب وموظفين.",
            "Your subscription ends soon", "Your {planName} subscription ends on {endDate}. Renew it to keep adding pitches and staff.",
            _ => DeepLinks.Billing),
        [NotificationTypes.SubscriptionGraceStarted] = new(NotificationCategory.Payments,
            "فترة سماح للاشتراك", "اشتراكك خلص، وعندك فترة سماح لحد {graceEnd}. الحجوزات شغالة عادي.",
            "Subscription grace period", "Your subscription ended; you have a grace period until {graceEnd}. Bookings keep working.",
            _ => DeepLinks.Billing),
        [NotificationTypes.SubscriptionExpired] = new(NotificationCategory.Payments,
            "انتهى الاشتراك", "اشتراكك انتهى. الحجوزات الحالية شغالة، لكن مش هتقدر تضيف ملاعب أو موظفين لحد التجديد.",
            "Subscription expired", "Your subscription expired. Existing bookings keep working, but you can't add pitches or staff until you renew.",
            _ => DeepLinks.Billing),
        [NotificationTypes.SubscriptionPaymentRecorded] = new(NotificationCategory.Payments,
            "تم تسجيل الدفع", "اتسجل دفع {amount} لاشتراك {planName}، والاشتراك ساري لحد {endDate}. الفاتورة رقم {invoiceNumber}.",
            "Payment recorded", "A payment of {amount} for {planName} was recorded; your subscription runs until {endDate}. Invoice {invoiceNumber}.",
            _ => DeepLinks.Billing),
        // Support conversations are transactional (the person asked for help), so they use the always-on category.
        [NotificationTypes.SupportTicketReplied] = new(NotificationCategory.Security,
            "رد جديد من الدعم", "رد فريق الدعم على تذكرتك {ticketNumber}.",
            "New reply from support", "Support replied to your ticket {ticketNumber}.",
            d => DeepLinks.From(d, "ticketId", DeepLinks.SupportTicket)),
        [NotificationTypes.SupportTicketResolved] = new(NotificationCategory.Security,
            "تم حل تذكرتك", "تم حل تذكرتك {ticketNumber}: {reason}",
            "Ticket resolved", "Your ticket {ticketNumber} was resolved: {reason}",
            d => DeepLinks.From(d, "ticketId", DeepLinks.SupportTicket)),
        [NotificationTypes.PaymentDisputeOpened] = new(NotificationCategory.Payments,
            "تم فتح نزاع على الدفع", "تم فتح نزاع على دفع الحجز {bookingReference} وسيتم مراجعته من فريق ملعبك.",
            "Payment dispute opened", "A payment dispute was opened for booking {bookingReference}; the Malabak team will review it.",
            d => DeepLinks.From(d, "bookingId", DeepLinks.Booking)),
        [NotificationTypes.PaymentDisputeResolved] = new(NotificationCategory.Payments,
            "تم الفصل في النزاع", "تم الفصل في نزاع الحجز {bookingReference}: {outcome}",
            "Payment dispute resolved", "The dispute on booking {bookingReference} was resolved: {outcome}",
            d => DeepLinks.From(d, "bookingId", DeepLinks.Booking)),
        [NotificationTypes.SubscriptionSuspended] = new(NotificationCategory.Payments,
            "تم إيقاف الاشتراك", "تم إيقاف اشتراكك: {reason}. تواصل مع الدعم.",
            "Subscription suspended", "Your subscription was suspended: {reason}. Please contact support.",
            _ => DeepLinks.Billing),
        [NotificationTypes.SubscriptionRequestApproved] = new(NotificationCategory.Payments,
            "تمت ترقية باقتك", "تمت الموافقة على طلب ترقية باقتك إلى {planName} بنجاح.",
            "Plan upgraded", "Your subscription has been upgraded to {planName}.",
            _ => DeepLinks.Billing),
        [NotificationTypes.SubscriptionRequestRejected] = new(NotificationCategory.Payments,
            "طلب ترقية الباقة", "تم رفض طلب ترقية الباقة: {reason}",
            "Plan upgrade rejected", "Your plan upgrade request was rejected: {reason}",
            _ => DeepLinks.Billing),
        [NotificationTypes.SubscriptionRequestInstructions] = new(NotificationCategory.Payments,
            "تعليمات سداد الباقة", "{instructions}",
            "Payment instructions", "{instructions}",
            _ => DeepLinks.Billing),
        [NotificationTypes.SubscriptionPaymentReported] = new(NotificationCategory.Payments,
            "تم إرسال إيصال السداد", "قام المالك {ownerName} بإرسال إيصال سداد لطلب ترقية باقة {planName}.",
            "Payment receipt submitted", "Owner {ownerName} submitted payment receipt for {planName} plan upgrade.",
            _ => DeepLinks.Billing),
        // Sent only when the user asks for it to check notifications reach the phone, so it must not wait for a
        // marketing opt-in; system messages always arrive.
        [NotificationTypes.WelcomeTest] = new(NotificationCategory.Security,
            "أهلًا بيك في ملعبك 👋", "نورت تطبيق ملعبك! نتمنالك تجربة ممتعة.",
            "Welcome to Mal3abk 👋", "Welcome to Mal3abk! We hope you enjoy the experience.",
            _ => null)
    };

    public static bool TryGet(string type, out NotificationTemplate template) => _templates.TryGetValue(type, out template!);

    public static IEnumerable<string> Types => _templates.Keys;

    /// <summary>
    /// Which app a notification type belongs to. Security notices, support replies and payment-dispute outcomes concern the
    /// whole account (the ticket or dispute may have been opened from either app), so they show in every app.
    /// Unknown types default to the player app, where they have always appeared.
    /// </summary>
    public static IReadOnlyCollection<NotificationSurface> SurfacesOf(string type) => type switch
    {
        _ when type.StartsWith("security.", StringComparison.Ordinal)
            || type.StartsWith("support.", StringComparison.Ordinal)
            || type == NotificationTypes.PaymentDisputeResolved => [NotificationSurface.Player, NotificationSurface.Venue, NotificationSurface.Admin],
        NotificationTypes.PaymentProofSubmitted or NotificationTypes.PaymentDisputeOpened or NotificationTypes.VenuePayoutRecorded => [NotificationSurface.Venue],
        _ when type.StartsWith("venue.", StringComparison.Ordinal)
            || type.StartsWith("staff.", StringComparison.Ordinal)
            || type.StartsWith("subscription.", StringComparison.Ordinal) => [NotificationSurface.Venue],
        _ => [NotificationSurface.Player]
    };

    /// <summary>Every known type that appears in <paramref name="surface"/>.</summary>
    public static IReadOnlyList<string> TypesFor(NotificationSurface surface) =>
        _templates.Keys.Where(type => SurfacesOf(type).Contains(surface)).ToList();

    /// <summary>Fills {placeholders}; missing values render empty rather than leaking the raw key.</summary>
    public static string Render(string text, IReadOnlyDictionary<string, string> data)
    {
        var result = text;
        foreach (var (key, value) in data)
        {
            result = result.Replace("{" + key + "}", value, StringComparison.Ordinal);
        }

        return System.Text.RegularExpressions.Regex.Replace(result, "\\{[a-zA-Z]+\\}", string.Empty,
            System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromMilliseconds(100));
    }
}
