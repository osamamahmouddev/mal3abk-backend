"use client";

import React, { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import type { Schemas } from "@malabak/api-client";
import { KpiCard, Page, Segmented, card, money, muted, type KpiTone } from "@/components/ui";
import { AlertTriangle, CalendarCheck, CalendarPlus, Clock, Coins, Headphones, LayoutGrid, MapPin, TrendingUp, UserPlus, Users } from "lucide-react";
import { QueryState, num } from "@/components/admin";
import { api, unwrap } from "@/lib/api";

type Dashboard = Schemas["AdminDashboardDto"];

const PERIODS: [string, string][] = [
  ["7", "٧ أيام"],
  ["30", "٣٠ يوم"],
  ["90", "٩٠ يوم"],
];

/** Headline tiles: label, figure key, how to show it, and the exact definition shown on hover/focus. */
const TILES: { key: string; label: string; money?: boolean; hint: string; icon: React.ElementType; tone: KpiTone; href: string }[] = [
  { key: "users.total", label: "المستخدمين", hint: "حسابات غير محذوفة دلوقتي", icon: Users, tone: "navy", href: "/users" },
  { key: "users.new", label: "مستخدمين جداد", hint: "اللي سجّلوا في الفترة", icon: UserPlus, tone: "navy", href: "/users" },
  { key: "venues.active", label: "ملاعب نشطة", hint: "معتمدة ومنشورة دلوقتي", icon: MapPin, tone: "green", href: "/venues" },
  { key: "pitches.active", label: "ملاعب فرعية نشطة", hint: "الملاعب الفرعية الشغالة في ملاعب نشطة", icon: LayoutGrid, tone: "green", href: "/venues" },
  { key: "bookings.created", label: "حجوزات اتعملت", hint: "حجوزات اتعملت في الفترة (من غير المسودات)", icon: CalendarPlus, tone: "navy", href: "/bookings" },
  { key: "bookings.confirmed", label: "حجوزات اتأكدت", hint: "حجوزات اتأكدت في الفترة (بوقت التأكيد)", icon: CalendarCheck, tone: "green", href: "/bookings" },
  { key: "mrr", label: "MRR", money: true, hint: "إيراد شهري متكرر: سعر الباقة الشهري، والسنوي ÷ ١٢، للاشتراكات المدفوعة دلوقتي", icon: TrendingUp, tone: "red", href: "/reports" },
  { key: "revenue.collected", label: "إيراد محصّل", money: true, hint: "مدفوعات اتسجلت في الفترة، من غير الفواتير الملغاة", icon: Coins, tone: "red", href: "/reports" },
  { key: "venues.pending_approval", label: "ملاعب مستنية موافقة", hint: "طلبات مستنية قرار دلوقتي", icon: Clock, tone: "amber", href: "/approvals" },
  { key: "disputes.open", label: "نزاعات مفتوحة", hint: "نزاعات إيصالات لسه متحلتش", icon: AlertTriangle, tone: "amber", href: "/disputes" },
  { key: "support.open", label: "تذاكر مفتوحة", hint: "تذاكر دعم مش محلولة ولا مقفولة", icon: Headphones, tone: "amber", href: "/support" },
];

const SERIES: { key: string; label: string; money?: boolean; accent: "navy" | "red" | "green" }[] = [
  { key: "bookings.created", label: "الحجوزات يوميًا", accent: "red" },
  { key: "users.new", label: "المستخدمين الجداد يوميًا", accent: "navy" },
  { key: "revenue.collected", label: "الإيراد المحصّل يوميًا", money: true, accent: "green" },
];

export default function OverviewPage() {
  const [days, setDays] = useState("30");
  const dashboard = useQuery({
    queryKey: ["dashboard", days],
    queryFn: () => {
      const to = new Date();
      const from = new Date(to.getTime() - (Number(days) - 1) * 86_400_000);
      const iso = (d: Date) => d.toISOString().slice(0, 10);
      return unwrap(api.GET("/api/v1/admin/dashboard", { params: { query: { from: iso(from), to: iso(to) } } }));
    },
  });

  return (
    <Page>
      <section className="relative isolate overflow-hidden rounded-[28px] bg-[#0F1B3D] px-5 py-6 text-white shadow-[0_22px_48px_-28px_rgba(15,27,61,0.75)] sm:px-8 sm:py-8">
        <div aria-hidden="true" className="absolute -left-12 -top-24 -z-10 size-72 rounded-full bg-[#D63B2F]/25 blur-3xl" />
        <div aria-hidden="true" className="absolute -bottom-28 right-[28%] -z-10 size-64 rounded-full bg-[#536CA7]/30 blur-3xl" />
        <div className="flex flex-col gap-6 lg:flex-row lg:items-end lg:justify-between">
          <div className="max-w-2xl">
            <span className="inline-flex items-center gap-2 rounded-full border border-white/15 bg-white/[0.08] px-3 py-1 text-xs font-semibold text-white/80">
              <span className="size-1.5 rounded-full bg-[#65D68A] shadow-[0_0_0_4px_rgba(101,214,138,0.13)]" /> لوحة متابعة ملعبك
            </span>
            <h1 className="mt-4 text-3xl font-extrabold tracking-tight sm:text-[38px]">نظرة عامة</h1>
            <p className="mt-2 max-w-xl text-sm leading-7 text-white/70">صورة واضحة لحركة المنصة، أداء الحجوزات، وما يحتاج متابعة من فريقك.</p>
          </div>
          <div className="flex flex-col gap-2 sm:flex-row sm:items-center">
            <span className="text-xs font-medium text-white/60 sm:ml-2">الفترة الزمنية</span>
            <div className="w-fit rounded-2xl border border-white/15 bg-white/[0.08] p-1">
              <Segmented label="الفترة" items={PERIODS} value={days} onChange={setDays} />
            </div>
          </div>
        </div>
        <div className="mt-6 flex items-center gap-2 border-t border-white/10 pt-4 text-xs text-white/60">
          <span className="size-1.5 rounded-full bg-[#65D68A]" /> الأرقام بتوقيت القاهرة · المقاييس الحالية لا تتأثر بالفترة المحددة
        </div>
      </section>
      <QueryState query={dashboard}>{(data) => <DashboardView data={data} />}</QueryState>
    </Page>
  );
}

function DashboardView({ data }: { data: Dashboard }) {
  const tiles = TILES.filter((t) => t.key in data.figures);
  const headlineKeys = new Set(["users.total", "venues.active", "bookings.confirmed", "revenue.collected"]);
  const headlines = tiles.filter((t) => headlineKeys.has(t.key));
  const operations = tiles.filter((t) => !headlineKeys.has(t.key));
  return (
    <>
      <section aria-label="المؤشرات الرئيسية" className="animate-fade-in-up">
        <div className="mb-3 flex items-end justify-between gap-3">
          <div><h2 className="text-lg font-bold text-[#0F1B3D]">مؤشرات المنصة</h2><p className={`mt-1 text-xs ${muted}`}>أهم الأرقام في لمحة سريعة</p></div>
          <span className="hidden rounded-full border border-[#DCE3EE] bg-white px-3 py-1 text-xs font-semibold text-[#5B6475] sm:inline-flex">ملخص الأداء</span>
        </div>
        <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        {headlines.map((t) => (
          <KpiCard
            key={t.key}
            label={t.label}
            value={t.money ? money(data.figures[t.key]) : num(data.figures[t.key])}
            hint={t.hint}
            icon={<t.icon className="size-4" aria-hidden />}
            tone={t.tone}
            href={t.href}
          />
        ))}
        </div>
      </section>

      {operations.length > 0 && <section aria-label="متابعة التشغيل" className="animate-fade-in-up">
        <div className="mb-3 flex items-end justify-between gap-3">
          <div><h2 className="text-lg font-bold text-[#0F1B3D]">متابعة التشغيل</h2><p className={`mt-1 text-xs ${muted}`}>طلبات ومؤشرات تحتاج انتباه الفريق</p></div>
        </div>
        <div className="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-4">
        {operations.map((t) => (
          <KpiCard key={t.key} label={t.label} value={t.money ? money(data.figures[t.key]) : num(data.figures[t.key])} hint={t.hint} icon={<t.icon className="size-4" aria-hidden />} tone={t.tone} href={t.href} />
        ))}
        </div>
      </section>}

      <section aria-label="تحليل الحركة" className="animate-fade-in-up">
        <div className="mb-3"><h2 className="text-lg font-bold text-[#0F1B3D]">تحليل الحركة</h2><p className={`mt-1 text-xs ${muted}`}>توزيع يومي يساعدك تلاحظ التغيّر والاتجاه</p></div>
      <div className="grid gap-3 md:grid-cols-2">
        {SERIES.filter((s) => data.series[s.key]).map((s) => (
          <Bars key={s.key} title={s.label} points={data.series[s.key]} asMoney={s.money} accent={s.accent} />
        ))}
        {Object.entries(data.distributions).map(([key, values]) => (
          <Distribution key={key} title={DISTRIBUTION_TITLES[key] ?? key} values={values} />
        ))}
      </div>
      </section>
    </>
  );
}

const DISTRIBUTION_TITLES: Record<string, string> = {
  "bookings.by_status": "الحجوزات حسب الحالة (في الفترة)",
  "users.by_role": "الحسابات حسب الدور",
  "venues.active_by_city": "الملاعب النشطة حسب المدينة",
  "support.open_by_category": "التذاكر المفتوحة حسب النوع",
};

const LABEL_TRANSLATIONS: Record<string, string> = {
  // Roles
  Player: "لاعب",
  VenueOwner: "صاحب ملعب",
  Admin: "مسؤول نظام",
  SuperAdmin: "سوبر أدمن",
  SupportAgent: "موظف دعم",
  VenueStaff: "موظف ملعب",
  Finance: "مالية ومحاسبة",

  // Booking statuses
  Pending: "قيد الانتظار",
  Confirmed: "مؤكد",
  Completed: "مكتمل",
  Cancelled: "ملغي",
  Expired: "منتهي",
  Refunded: "مسترجع",
  Disputed: "قيد النزاع",

  // Support categories
  Subscription: "اشتراكات وفواتير",
  Booking: "حجوزات",
  Account: "حساب ودخول",
  Venue: "ملاعب",
  General: "عام",
  Technical: "مشاكل تقنية",

  // Egyptian Cities / Governorates (English to Arabic)
  Cairo: "القاهرة",
  Alexandria: "الإسكندرية",
  Giza: "الجيزة",
  Qalyubia: "القليوبية",
  Sharqia: "الشرقية",
  Dakahlia: "الدقهلية",
  Gharbia: "الغربية",
  Monufia: "المنوفية",
  Beheira: "البحيرة",
  KafrElSheikh: "كفر الشيخ",
  Damietta: "دمياط",
  PortSaid: "بورسعيد",
  Ismailia: "الإسماعيلية",
  Suez: "السويس",
  Fayoum: "الفيوم",
  BeniSuef: "بني سويف",
  Minya: "المنيا",
  Asyut: "أسيوط",
  Sohag: "سوهاج",
  Qena: "قنا",
  Luxor: "الأقصر",
  Aswan: "أسوان",
  RedSea: "البحر الأحمر",
  NewValley: "الوادي الجديد",
  Matrouh: "مطروح",
  NorthSinai: "شمال سيناء",
  SouthSinai: "جنوب سيناء",
};

const BAR_ACCENTS = {
  red: {
    bar: "from-[#D63B2F] to-[#E86A5F]",
    hover: "group-hover:from-[#B92B20] group-hover:to-[#D63B2F]",
    badge: "bg-red-50 text-[#C7362A] border-red-100",
    dot: "bg-[#D63B2F]",
  },
  navy: {
    bar: "from-[#0F1B3D] to-[#2B4380]",
    hover: "group-hover:from-[#09122B] group-hover:to-[#1E3266]",
    badge: "bg-slate-100 text-[#0F1B3D] border-slate-200",
    dot: "bg-[#0F1B3D]",
  },
  green: {
    bar: "from-[#1F6B3A] to-[#34A853]",
    hover: "group-hover:from-[#16522B] group-hover:to-[#1F6B3A]",
    badge: "bg-emerald-50 text-[#1F6B3A] border-emerald-100",
    dot: "bg-[#1F6B3A]",
  },
} as const;

const DIST_COLORS = [
  "bg-gradient-to-l from-[#0F1B3D] to-[#2B4380]",
  "bg-gradient-to-l from-[#D63B2F] to-[#E86A5F]",
  "bg-gradient-to-l from-[#1F6B3A] to-[#34A853]",
  "bg-gradient-to-l from-[#D97706] to-[#F59E0B]",
  "bg-gradient-to-l from-[#475569] to-[#64748B]",
];

const DIST_DOTS = ["bg-[#0F1B3D]", "bg-[#D63B2F]", "bg-[#1F6B3A]", "bg-[#D97706]", "bg-[#64748B]"];

function fmtShortDay(isoDay: string) {
  const parts = isoDay.split("-");
  if (parts.length !== 3) return isoDay;
  return `${num(Number(parts[2]))}/${num(Number(parts[1]))}`;
}

function Bars({
  title,
  points,
  asMoney,
  accent = "red",
}: {
  title: string;
  points: Schemas["SeriesPoint"][];
  asMoney?: boolean;
  accent?: "red" | "navy" | "green";
}) {
  const [hoveredIdx, setHoveredIdx] = useState<number | null>(null);
  const max = Math.max(1, ...points.map((p) => p.value));
  const total = points.reduce((sum, p) => sum + p.value, 0);
  const peak = points.reduce((best, p) => (p.value > best.value ? p : best), points[0] ?? { day: "", value: 0 });
  const fmtVal = (v: number) => (asMoney ? money(v) : num(v));
  const theme = BAR_ACCENTS[accent];
  const activePoint = hoveredIdx !== null ? points[hoveredIdx] : null;

  return (
    <figure className={`${card} rounded-2xl p-5 flex flex-col gap-4`}>
      <figcaption className="flex items-start justify-between gap-3">
        <div className="flex flex-col gap-1">
          <div className="flex items-center gap-2">
            <span className={`size-2 rounded-full ${theme.dot}`} aria-hidden />
            <span className="text-[15px] font-bold text-slate-900">{title}</span>
          </div>
          <span className={`text-[12px] ${muted}`}>
            {activePoint
              ? `${fmtShortDay(activePoint.day)} · ${fmtVal(activePoint.value)}`
              : peak.value > 0
                ? `أعلى يوم: ${fmtShortDay(peak.day)} (${fmtVal(peak.value)})`
                : "لا توجد حركة مسجلة في هذه الفترة"}
          </span>
        </div>
        <span className={`px-2.5 py-1 rounded-full text-xs font-extrabold border ${theme.badge}`}>
          الإجمالي: {fmtVal(total)}
        </span>
      </figcaption>

      <div className="relative pt-2">
        {/* Subtle horizontal dashed gridlines */}
        <div className="pointer-events-none absolute inset-x-0 top-2 bottom-0 flex flex-col justify-between">
          <div className="border-b border-dashed border-slate-200/80 flex items-center justify-end">
            <span className="text-[10px] font-medium text-slate-400 bg-white/80 px-1 -mt-2">{fmtVal(max)}</span>
          </div>
          <div className="border-b border-dashed border-slate-200/60 flex items-center justify-end">
            <span className="text-[10px] font-medium text-slate-400 bg-white/80 px-1 -mt-2">{fmtVal(Math.round(max / 2))}</span>
          </div>
          <div className="border-b border-slate-200" />
        </div>

        <div
          className="relative flex items-end gap-[3px] h-36 pt-4"
          role="img"
          aria-label={`${title}: الإجمالي ${fmtVal(total)}`}
        >
          {points.map((p, idx) => {
            const pct = p.value > 0 ? Math.max(6, (p.value / max) * 100) : 0;
            const isHovered = hoveredIdx === idx;
            return (
              <div
                key={p.day}
                onMouseEnter={() => setHoveredIdx(idx)}
                onMouseLeave={() => setHoveredIdx(null)}
                className="group relative flex-1 h-full flex items-end justify-center cursor-pointer"
              >
                {isHovered && (
                  <div className="pointer-events-none absolute -top-7 z-20 whitespace-nowrap rounded-lg bg-slate-900 px-2 py-1 text-[11px] font-bold text-white shadow-md">
                    {fmtShortDay(p.day)}: {fmtVal(p.value)}
                  </div>
                )}
                {p.value > 0 ? (
                  <div
                    className={`w-full rounded-t-md bg-gradient-to-t ${theme.bar} ${theme.hover} transition-all duration-300 ease-out ${
                      isHovered ? "scale-y-[1.03] shadow-sm" : ""
                    }`}
                    style={{ height: `${pct}%` }}
                  />
                ) : (
                  <div className="w-full h-[2px] rounded-full bg-slate-200/70 group-hover:bg-slate-300 transition-colors" />
                )}
              </div>
            );
          })}
        </div>
      </div>

      {points.length > 1 && (
        <div className="flex items-center justify-between text-[11px] font-medium text-slate-400 pt-0.5">
          <span>{fmtShortDay(points[0].day)}</span>
          <span>{fmtShortDay(points[Math.floor(points.length / 2)].day)}</span>
          <span>{fmtShortDay(points[points.length - 1].day)}</span>
        </div>
      )}
    </figure>
  );
}

function Distribution({ title, values }: { title: string; values: Record<string, number> }) {
  // Normalize and group by translated label in case English & Arabic versions exist for the same entity (e.g. Cairo & القاهرة)
  const grouped: Record<string, number> = {};
  for (const [k, v] of Object.entries(values)) {
    const localized = LABEL_TRANSLATIONS[k] ?? k;
    grouped[localized] = (grouped[localized] ?? 0) + v;
  }

  const entries = Object.entries(grouped).sort((a, b) => b[1] - a[1]);
  const rawTotal = entries.reduce((s, [, v]) => s + v, 0);
  const total = Math.max(1, rawTotal);

  return (
    <section className={`${card} rounded-2xl p-5 flex flex-col gap-3.5`}>
      <div className="flex items-center justify-between gap-2">
        <h2 className="text-[15px] font-bold text-slate-900">{title}</h2>
        {rawTotal > 0 && (
          <span className="px-2.5 py-0.5 rounded-full text-xs font-bold bg-slate-100 text-slate-700 border border-slate-200">
            {num(rawTotal)}
          </span>
        )}
      </div>

      {entries.length === 0 ? (
        <div className="flex-1 min-h-[110px] rounded-xl bg-slate-50/80 border border-dashed border-slate-200 flex items-center justify-center text-xs font-medium text-slate-400">
          لا توجد بيانات مسجلة في هذه الفترة
        </div>
      ) : (
        <div className="flex flex-col gap-3">
          {entries.map(([k, v], i) => {
            const pct = Math.round((v / total) * 100);
            const barColor = DIST_COLORS[i % DIST_COLORS.length];
            const dotColor = DIST_DOTS[i % DIST_DOTS.length];
            return (
              <div key={k} className="flex flex-col gap-1.5">
                <div className="flex items-center justify-between gap-2 text-[13px]">
                  <div className="flex items-center gap-2 min-w-0">
                    <span className={`size-2 rounded-full shrink-0 ${dotColor}`} aria-hidden />
                    <span className="truncate font-semibold text-slate-800" title={k}>
                      {k}
                    </span>
                  </div>
                  <div className="flex items-center gap-2 shrink-0">
                    <span className="text-[11px] font-semibold text-slate-400">{num(pct)}٪</span>
                    <span className="min-w-[2rem] text-left font-extrabold text-slate-900">{num(v)}</span>
                  </div>
                </div>
                <div className="w-full h-2.5 rounded-full bg-slate-100 overflow-hidden">
                  <div
                    className={`h-full rounded-full transition-all duration-500 ${barColor}`}
                    style={{ width: `${v > 0 ? Math.max(3, (v / total) * 100) : 0}%` }}
                  />
                </div>
              </div>
            );
          })}
        </div>
      )}
    </section>
  );
}
