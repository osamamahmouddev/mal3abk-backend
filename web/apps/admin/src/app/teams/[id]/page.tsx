"use client";

import Link from "next/link";
import { InternalGames } from "@/components/teams/internal-games";
import { getMessages } from "@malabak/i18n";
import { useParams, useRouter } from "next/navigation";
import { useState, type ReactNode } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  ArrowRight,
  Ban,
  CalendarDays,
  ChevronLeft,
  ClipboardList,
  MessageCircle,
  ShieldAlert,
  ShieldCheck,
  Users,
} from "lucide-react";
import {
  Page,
  PageHeader,
  Pill,
  ReasonModal,
  type ReasonRequest,
  Tabs,
  btnDanger,
  btnOutline,
  btnPrimary,
  btnSmall,
  card,
  muted,
} from "@/components/ui";
import { Pager, QueryState, fmtDate, fmtDateTime, num, useNotice } from "@/components/admin";
import { api, unwrap } from "@/lib/api";

const adminApi = api as any;
const PAGE_SIZE = 20;
type DetailTab = "internal-games" | "overview" | "members" | "matches" | "challenges" | "chat" | "discipline";

type TeamDetail = {
  id: string;
  name: string;
  slug: string;
  description?: string | null;
  logoUrl?: string | null;
  coverUrl?: string | null;
  city: string;
  governorate: string;
  district?: string | null;
  captainId: string;
  captainName: string;
  isPublic: boolean;
  isRecruiting: boolean;
  isOpenForChallenges: boolean;
  isSuspended: boolean;
  suspensionReason?: string | null;
  suspendedAtUtc?: string | null;
  rating: number;
  ratingDeviation: number;
  matchesPlayed: number;
  wins: number;
  draws: number;
  losses: number;
  goalsFor: number;
  goalsAgainst: number;
  tacticsFormationName?: string | null;
  tacticsPlayersPerSide?: number | null;
  tacticsUpdatedAtUtc?: string | null;
  createdAtUtc: string;
  updatedAtUtc?: string | null;
  membersCount: number;
  pendingJoinRequestsCount: number;
  reportsCount: number;
  members: TeamMember[];
  joinRequests: JoinRequest[];
  reports: TeamReport[];
};
type TeamMember = {
  id: string;
  playerId: string;
  playerName: string;
  avatarUrl?: string | null;
  role: number;
  jerseyNumber?: number | null;
  position?: string | null;
  joinedAtUtc: string;
};
type JoinRequest = {
  id: string;
  playerId: string;
  playerName: string;
  message?: string | null;
  status: number;
  createdAtUtc: string;
  reviewedAtUtc?: string | null;
};
type TeamReport = {
  id: string;
  reporterTeamId: string;
  reporterTeamName?: string | null;
  reporterPlayerId: string;
  matchId?: string | null;
  challengeId?: string | null;
  category: number;
  description: string;
  status: number;
  penaltyType: number;
  pointsDeducted?: number | null;
  adminDecisionNotes?: string | null;
  appealReason?: string | null;
  createdAtUtc: string;
  adminReviewedAtUtc?: string | null;
};
type PageData<T> = { items: T[]; totalCount: number; page: number; pageSize: number };
type TeamMatch = {
  id: string;
  challengeId?: string | null;
  homeTeamId: string;
  homeTeamName: string;
  awayTeamId: string;
  awayTeamName: string;
  scheduledStartUtc: string;
  scheduledEndUtc: string;
  durationMinutes: number;
  status: string;
  outcome: string;
  homeScore?: number | null;
  awayScore?: number | null;
  resultStatus: string;
  venueName?: string | null;
  venueBookingStatus: string;
  bookingId?: string | null;
  cancellationKind: string;
  cancellationReason?: string | null;
  createdAtUtc: string;
};
type TeamChallenge = {
  id: string;
  challengerTeamId: string;
  challengerTeamName: string;
  challengedTeamId: string;
  challengedTeamName: string;
  proposedDateUtc: string;
  proposedDurationMinutes: number;
  status: string;
  proposedVenueName?: string | null;
  matchId?: string | null;
  bookingId?: string | null;
  currentTurnTeamId: string;
  acceptedAtUtc?: string | null;
  declinedAtUtc?: string | null;
  declinedReason?: string | null;
  notes?: string | null;
  createdAtUtc: string;
};
type ChatMessage = {
  id: string;
  body: string;
  senderName?: string | null;
  createdAtUtc: string;
  status: string;
};

const roleLabels: Record<number, string> = { 1: "كابتن", 2: "نائب كابتن", 3: "عضو" };
const requestLabels: Record<number, string> = { 1: "معلّق", 2: "مقبول", 3: "مرفوض", 4: "ملغي" };
const reportStatusLabels: Record<number, string> = { 1: "مستني مراجعة", 2: "اتقبل", 3: "اترفض", 4: "متطعن فيه", 5: "الطعن اترفض", 6: "الطعن اتقبل" };
const penaltyLabels: Record<number, string> = { 0: "بدون عقوبة", 1: "إنذار", 2: "خصم نقاط", 3: "إيقاف" };
const categoryLabels: Record<number, string> = { 1: "عنف", 2: "غياب", 3: "تزوير قائمة", 4: "إساءة للحكم", 5: "سلوك غير رياضي" };
const statusLabels: Record<string, string> = {
  Scheduled: "مجدولة",
  InProgress: "جارية",
  Completed: "انتهت",
  Disputed: "متنازع عليها",
  Cancelled: "ملغاة",
  Pending: "معلّق",
  CounterProposed: "عرض مضاد",
  Accepted: "مقبول",
  Declined: "مرفوض",
  Expired: "منتهي",
};

export default function AdminTeamDetailsPage() {
  const params = useParams<{ id: string }>();
  const router = useRouter();
  const teamId = params?.id ?? "";
  const notice = useNotice();
  const [tab, setTab] = useState<DetailTab>("overview");
  const [reason, setReason] = useState<ReasonRequest | null>(null);
  const [matchesPage, setMatchesPage] = useState(1);
  const [challengesPage, setChallengesPage] = useState(1);
  const [chatPage, setChatPage] = useState(1);
  const queryClient = useQueryClient();

  const detail = useQuery({
    queryKey: ["admin-team", teamId],
    enabled: Boolean(teamId),
    queryFn: () => unwrap<TeamDetail>(adminApi.GET("/api/v1/admin/moderation/teams/{teamId}", { params: { path: { teamId } } })),
  });
  const matches = useQuery({
    queryKey: ["admin-team-matches", teamId, matchesPage],
    enabled: Boolean(teamId) && tab === "matches",
    queryFn: () => unwrap<PageData<TeamMatch>>(adminApi.GET("/api/v1/admin/moderation/teams/{teamId}/matches", { params: { path: { teamId }, query: { page: matchesPage, pageSize: PAGE_SIZE } } })),
  });
  const challenges = useQuery({
    queryKey: ["admin-team-challenges", teamId, challengesPage],
    enabled: Boolean(teamId) && tab === "challenges",
    queryFn: () => unwrap<PageData<TeamChallenge>>(adminApi.GET("/api/v1/admin/moderation/teams/{teamId}/challenges", { params: { path: { teamId }, query: { page: challengesPage, pageSize: PAGE_SIZE } } })),
  });
  const messages = useQuery({
    queryKey: ["admin-team-chat", teamId, chatPage],
    enabled: Boolean(teamId) && tab === "chat",
    queryFn: () => unwrap<PageData<ChatMessage>>(adminApi.GET("/api/v1/admin/chat/messages", { params: { query: { teamId, isGlobal: false, page: chatPage, pageSize: PAGE_SIZE } } })),
  });
  const change = useMutation({
    mutationFn: ({ suspend, text }: { suspend: boolean; text: string }) =>
      suspend
        ? unwrap(adminApi.POST("/api/v1/admin/moderation/teams/{teamId}/suspend", { params: { path: { teamId } }, body: { reason: text } }))
        : unwrap(adminApi.POST("/api/v1/admin/moderation/teams/{teamId}/reactivate", { params: { path: { teamId } }, body: { reason: text } })),
    onSuccess: async (_, { suspend }) => {
      notice.ok(suspend ? "اتوقف الفريق واتسجل القرار." : "الفريق رجع نشط واتسجل القرار.");
      await queryClient.invalidateQueries({ queryKey: ["admin-team", teamId] });
      await queryClient.invalidateQueries({ queryKey: ["admin-teams"] });
    },
    onError: notice.fail,
  });

  return (
    <Page>
      <div className="flex items-center gap-2 mb-2">
        <button type="button" onClick={() => router.back()} className={btnOutline}><ArrowRight className="size-4" /> رجوع للفرق</button>
        <Link href="/chat" className={btnSmall}><MessageCircle className="size-4" /> مراقبة الشات</Link>
      </div>
      <QueryState<TeamDetail> query={detail} emptyTitle="الفريق مش موجود" emptyDescription="الفريق المطلوب غير متاح أو تم حذفه." emptyIcon="users">
        {(team) => (
          <>
            <PageHeader
              title={team.name}
              sub={`${team.governorate} · ${team.city}${team.district ? ` · ${team.district}` : ""} · اتسجل ${fmtDate(team.createdAtUtc)}`}
              children={
                <div className="flex flex-wrap gap-2">
                  {team.isSuspended ? (
                    <button type="button" className={btnPrimary} onClick={() => setReason({ title: "رفع إيقاف الفريق", body: team.suspensionReason ?? "", confirmLabel: "رفع الإيقاف", onConfirm: (text) => change.mutate({ suspend: false, text }) })}>
                      <ShieldCheck className="size-4" /> رفع الإيقاف
                    </button>
                  ) : (
                    <button type="button" className={btnDanger} onClick={() => setReason({ title: `إيقاف ${team.name}`, body: "الفريق هيتوقف عن التحديات والنتائج والأعضاء الجدد. اكتب سبب القرار.", confirmLabel: "إيقاف الفريق", onConfirm: (text) => change.mutate({ suspend: true, text }) })}>
                      <Ban className="size-4" /> إيقاف الفريق
                    </button>
                  )}
                </div>
              }
            />
            {notice.node}
            <TeamHero team={team} />
            <Tabs<DetailTab>
              tabs={[
                ["overview", "نظرة عامة"],
                ["members", `الأعضاء (${num(team.membersCount)})`],
                ["matches", "المباريات"],
                ["internal-games", getMessages("ar").internalGames.title],
                ["challenges", "التحديات"],
                ["chat", "الشات"],
                ["discipline", "البلاغات والعقوبات"],
              ]}
              value={tab}
              onChange={setTab}
            />
            {tab === "overview" && <Overview team={team} onOpenTab={setTab} />}
            {tab === "members" && <Members team={team} />}
            {tab === "internal-games" && <InternalGames teamId={teamId} />}
            {tab === "matches" && <Matches query={matches} page={matchesPage} onPageChange={setMatchesPage} />}
            {tab === "challenges" && <Challenges query={challenges} page={challengesPage} onPageChange={setChallengesPage} />}
            {tab === "chat" && <TeamChat query={messages} teamId={team.id} onPageChange={setChatPage} />}
            {tab === "discipline" && <Discipline team={team} />}
          </>
        )}
      </QueryState>
      <ReasonModal request={reason} onClose={() => setReason(null)} />
    </Page>
  );
}

function TeamHero({ team }: { team: TeamDetail }) {
  return (
    <section className={`${card} rounded-[22px] overflow-hidden mb-4`}>
      <div className="h-2 bg-brand-red" />
      <div className="p-5 md:p-6 flex flex-wrap items-start gap-4">
        <div className="size-16 rounded-2xl bg-ink text-white grid place-items-center text-2xl font-black shrink-0">
          {team.name.slice(0, 1)}
        </div>
        <div className="min-w-[220px] flex-1">
          <div className="flex flex-wrap items-center gap-2">
            <h2 className="text-xl font-extrabold">ملف الفريق</h2>
            <Pill tone={team.isSuspended ? "bad" : "ok"}>{team.isSuspended ? "موقوف" : "نشط"}</Pill>
            {!team.isPublic && <Pill tone="warn">خاص</Pill>}
          </div>
          <p className={`mt-1 text-sm ${muted}`}>{team.description || "لا يوجد وصف للفريق."}</p>
          {team.isSuspended && <p className="mt-2 text-sm text-[#A8261C]">سبب الإيقاف: {team.suspensionReason || "—"}</p>}
        </div>
        <div className="grid grid-cols-2 sm:grid-cols-4 gap-2 w-full lg:w-auto">
          <Stat label="الأعضاء" value={num(team.membersCount)} />
          <Stat label="المباريات" value={num(team.matchesPlayed)} />
          <Stat label="التقييم" value={num(team.rating)} />
          <Stat label="البلاغات" value={num(team.reportsCount)} tone={team.reportsCount > 0 ? "warn" : "normal"} />
        </div>
      </div>
    </section>
  );
}

function Stat({ label, value, tone = "normal" }: { label: string; value: string; tone?: "normal" | "warn" }) {
  return <div className={`rounded-xl px-3 py-2 min-w-[90px] ${tone === "warn" ? "bg-amber-50 text-amber-800" : "bg-[#F6F7FA] text-ink"}`}><div className="text-[11px] font-semibold text-[#687386]">{label}</div><strong className="text-lg">{value}</strong></div>;
}

function Overview({ team, onOpenTab }: { team: TeamDetail; onOpenTab: (tab: DetailTab) => void }) {
  return (
    <div className="grid lg:grid-cols-[1.25fr_0.75fr] gap-4">
      <section className={`${card} rounded-[18px] p-4 flex flex-col gap-4`}>
        <div className="flex items-center gap-2"><ClipboardList className="size-5 text-brand-red" /><h2 className="text-[15px] font-bold">ملخص الأداء</h2></div>
        <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
          <Metric label="فوز" value={team.wins} />
          <Metric label="تعادل" value={team.draws} />
          <Metric label="خسارة" value={team.losses} />
          <Metric label="الأهداف" value={`${num(team.goalsFor)} / ${num(team.goalsAgainst)}`} />
        </div>
        <div className="flex flex-wrap gap-2 text-sm"><span className={muted}>الكابتن:</span><strong>{team.captainName}</strong><span className={muted}>·</span><span className={muted}>طلبات انضمام معلقة:</span><strong>{num(team.pendingJoinRequestsCount)}</strong></div>
      </section>
      <section className={`${card} rounded-[18px] p-4 flex flex-col gap-3`}>
        <div className="flex items-center gap-2"><Users className="size-5 text-brand-red" /><h2 className="text-[15px] font-bold">الوصول السريع</h2></div>
        <QuickLink icon={<Users className="size-4" />} label="عرض الأعضاء" count={team.membersCount} onClick={() => onOpenTab("members")} />
        <QuickLink icon={<CalendarDays className="size-4" />} label="مراجعة المباريات" count={team.matchesPlayed} onClick={() => onOpenTab("matches")} />
        <QuickLink icon={<ShieldAlert className="size-4" />} label="البلاغات والعقوبات" count={team.reportsCount} onClick={() => onOpenTab("discipline")} />
        <Link href={`/chat?teamId=${team.id}&teamName=${encodeURIComponent(team.name)}`} className={`${btnOutline} justify-between`}><span className="inline-flex items-center gap-2"><MessageCircle className="size-4" /> فتح سجل شات الفريق</span><ChevronLeft className="size-4" /></Link>
      </section>
      <section className={`${card} rounded-[18px] p-4 lg:col-span-2`}>
        <h2 className="text-[15px] font-bold mb-3">إعدادات الفريق</h2>
        <div className="flex flex-wrap gap-2"><Pill tone={team.isRecruiting ? "ok" : "neutral"}>{team.isRecruiting ? "يستقبل أعضاء" : "لا يستقبل أعضاء"}</Pill><Pill tone={team.isOpenForChallenges ? "ok" : "neutral"}>{team.isOpenForChallenges ? "يستقبل تحديات" : "لا يستقبل تحديات"}</Pill>{team.tacticsFormationName && <Pill tone="navy">الخطة: {team.tacticsFormationName}</Pill>}</div>
      </section>
    </div>
  );
}

function Metric({ label, value }: { label: string; value: number | string }) { return <div className="rounded-xl bg-[#F6F7FA] p-3"><span className={`block text-xs ${muted}`}>{label}</span><strong className="text-xl">{typeof value === "number" ? num(value) : value}</strong></div>; }
function QuickLink({ icon, label, count, onClick }: { icon: ReactNode; label: string; count: number; onClick: () => void }) { return <button type="button" className="flex items-center justify-between gap-2 rounded-xl border border-[#E7EAF0] p-3 text-sm hover:border-brand-red hover:bg-red-50/30 transition-colors" onClick={onClick}><span className="inline-flex items-center gap-2">{icon}{label}</span><Pill tone="neutral">{num(count)}</Pill></button>; }

function Members({ team }: { team: TeamDetail }) {
  return <QueryState<TeamDetail> query={{ isLoading: false, error: null, data: team } as any} isEmpty={(data) => data.members.length === 0} emptyTitle="لا يوجد أعضاء" emptyDescription="لا يوجد أعضاء نشطون في الفريق حالياً." emptyIcon="users">{(data) => <div className="grid md:grid-cols-2 xl:grid-cols-3 gap-3">{data.members.map((member) => <article key={member.id} className={`${card} rounded-[16px] p-4 flex items-center gap-3`}><div className="size-11 rounded-full bg-ink text-white grid place-items-center font-bold overflow-hidden">{member.avatarUrl ? <img src={member.avatarUrl} alt="" className="size-full object-cover" /> : member.playerName.slice(0, 1)}</div><div className="min-w-0 flex-1"><strong className="block truncate">{member.playerName}</strong><div className={`text-xs ${muted}`}>{roleLabels[member.role] ?? "عضو"}{member.position ? ` · ${member.position}` : ""}</div><div className={`text-[11px] ${muted}`}>انضم {fmtDate(member.joinedAtUtc)}{member.jerseyNumber ? ` · رقم ${num(member.jerseyNumber)}` : ""}</div></div>{member.playerId === team.captainId && <Pill tone="warn">الكابتن</Pill>}</article>)}</div>}</QueryState>;
}

function Matches({ query, page, onPageChange }: { query: any; page: number; onPageChange: (page: number) => void }) {
  return <QueryState query={query} isEmpty={(data: PageData<TeamMatch>) => data.items.length === 0} emptyTitle="لا توجد مباريات" emptyDescription="الفريق لسه ما لعبش مباريات مسجلة." emptyIcon="calendar">{(data: PageData<TeamMatch>) => <div className="flex flex-col gap-3">{data.items.map((match) => <article key={match.id} className={`${card} rounded-[16px] p-4 flex flex-wrap items-center gap-3`}><div className="size-10 rounded-xl bg-[#EEF2F6] grid place-items-center text-ink"><CalendarDays className="size-5" /></div><div className="flex-1 min-w-[220px]"><strong>{match.homeTeamName} <span className="text-[#9AA3B2]">{match.homeScore ?? "—"} - {match.awayScore ?? "—"}</span> {match.awayTeamName}</strong><div className={`mt-1 text-xs ${muted}`}>{fmtDateTime(match.scheduledStartUtc)} · {match.venueName || "بدون ملعب محدد"}</div></div><div className="flex flex-wrap gap-2"><Pill tone={match.status === "Completed" ? "ok" : match.status === "Cancelled" ? "bad" : "neutral"}>{statusLabels[match.status] || match.status}</Pill><Pill tone={match.venueBookingStatus === "Confirmed" ? "ok" : "neutral"}>{match.venueBookingStatus === "NotRequired" ? "ملعب غير مطلوب" : match.venueBookingStatus}</Pill></div></article>)}<Pager page={data.page} pageSize={data.pageSize} total={data.totalCount} onChange={onPageChange} /></div>}</QueryState>;
}

function Challenges({ query, page, onPageChange }: { query: any; page: number; onPageChange: (page: number) => void }) {
  return <QueryState query={query} isEmpty={(data: PageData<TeamChallenge>) => data.items.length === 0} emptyTitle="لا توجد تحديات" emptyDescription="لا توجد تحديات مسجلة لهذا الفريق." emptyIcon="shield">{(data: PageData<TeamChallenge>) => <div className="flex flex-col gap-3">{data.items.map((challenge) => <article key={challenge.id} className={`${card} rounded-[16px] p-4 flex flex-wrap items-start gap-3`}><div className="size-10 rounded-xl bg-[#EEF2F6] grid place-items-center text-ink"><ShieldCheck className="size-5" /></div><div className="flex-1 min-w-[220px]"><strong>{challenge.challengerTeamName} <span className="text-[#9AA3B2]">ضد</span> {challenge.challengedTeamName}</strong><div className={`mt-1 text-xs ${muted}`}>{fmtDateTime(challenge.proposedDateUtc)} · {challenge.proposedDurationMinutes} دقيقة · {challenge.proposedVenueName || "بدون ملعب محدد"}</div>{challenge.declinedReason && <p className="mt-2 text-xs text-[#A8261C]">سبب الرفض: {challenge.declinedReason}</p>}</div><Pill tone={challenge.status === "Accepted" ? "ok" : challenge.status === "Declined" || challenge.status === "Cancelled" ? "bad" : "warn"}>{statusLabels[challenge.status] || challenge.status}</Pill></article>)}<Pager page={data.page} pageSize={data.pageSize} total={data.totalCount} onChange={onPageChange} /></div>}</QueryState>;
}

function TeamChat({ query, teamId, onPageChange }: { query: any; teamId: string; onPageChange: (page: number) => void }) {
  return <div className="flex flex-col gap-3"><div className={`${card} rounded-[16px] p-4 flex items-center justify-between gap-3`}><div><h2 className="text-[15px] font-bold">رسائل شات الفريق</h2><p className={`text-xs ${muted}`}>الرسائل محفوظة حسب سياسة الاحتفاظ الحالية، وتقدر تفتح أدوات المراقبة للحذف أو الحظر.</p></div><Link href={`/chat?teamId=${teamId}`} className={btnOutline}>فتح المراقبة</Link></div><QueryState query={query} isEmpty={(data: PageData<ChatMessage>) => data.items.length === 0} emptyTitle="لا توجد رسائل" emptyDescription="لا توجد رسائل محفوظة لهذا الفريق حالياً." emptyIcon="inbox">{(data: PageData<ChatMessage>) => <div className="flex flex-col gap-3"><div className={`${card} rounded-[16px] overflow-hidden divide-y divide-[#EEF0F5]`}>{data.items.map((message) => <div key={message.id} className="p-4 flex items-start gap-3"><MessageCircle className="size-5 text-ink mt-1" /><div className="min-w-0 flex-1"><p className="text-sm leading-7 break-words">{message.body}</p><div className={`mt-1 text-xs ${muted}`}>{message.senderName || "مستخدم غير معروف"} · {fmtDateTime(message.createdAtUtc)}{message.status === "Deleted" && " · محذوفة"}</div></div></div>)}</div><Pager page={data.page} pageSize={data.pageSize} total={data.totalCount} onChange={onPageChange} /></div>}</QueryState></div>;
}

function Discipline({ team }: { team: TeamDetail }) {
  return <div className="flex flex-col gap-3"><div className={`${card} rounded-[16px] p-4 flex flex-wrap items-center gap-3`}><ShieldAlert className="size-5 text-brand-red" /><div className="flex-1"><strong>سجل البلاغات والعقوبات</strong><p className={`text-xs ${muted}`}>الإنذار بيتسجل مع قرار البلاغ، والإيقاف إجراء إداري منفصل وبيظهر في أعلى الملف.</p></div><Link href="/teams?tab=reports" className={btnOutline}>فتح قائمة البلاغات</Link></div><QueryState<TeamDetail> query={{ isLoading: false, error: null, data: team } as any} isEmpty={(data) => data.reports.length === 0} emptyTitle="لا توجد بلاغات" emptyDescription="لا توجد بلاغات أو عقوبات مسجلة على الفريق حالياً." emptyIcon="check">{(data) => <div className="flex flex-col gap-3">{data.reports.map((report) => <article key={report.id} className={`${card} rounded-[16px] p-4 flex flex-col gap-2`}><div className="flex flex-wrap items-center gap-2"><strong>{categoryLabels[report.category] || "بلاغ سلوك"}</strong><Pill tone={report.penaltyType === 3 ? "bad" : report.penaltyType === 1 ? "warn" : "neutral"}>{penaltyLabels[report.penaltyType] || "بدون عقوبة"}</Pill><Pill tone={report.status === 2 || report.status === 5 ? "ok" : report.status === 1 || report.status === 4 ? "warn" : "neutral"}>{reportStatusLabels[report.status] || String(report.status)}</Pill><span className={`text-xs ${muted} ms-auto`}>{fmtDateTime(report.createdAtUtc)}</span></div><p className="text-sm leading-7">{report.description}</p><div className={`text-xs ${muted}`}>المبلّغ: {report.reporterTeamName || "فريق غير معروف"}{report.challengeId ? ` · التحدي: ${report.challengeId}` : ""}{report.pointsDeducted ? ` · خصم ${num(report.pointsDeducted)} نقطة` : ""}</div>{report.adminDecisionNotes && <p className="rounded-xl bg-[#F6F7FA] p-3 text-sm">ملاحظات الإدارة: {report.adminDecisionNotes}</p>}</article>)}</div>}</QueryState></div>;
}
