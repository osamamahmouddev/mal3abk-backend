"use client";

import React, { useEffect, useState } from "react";
import { useQuery } from "@tanstack/react-query";
import type { Schemas } from "@malabak/api-client";
import {
    Clock,
    MousePointerClick,
    Smartphone,
    UserCheck,
    Users,
} from "lucide-react";
import {
    KpiCard,
    Page,
    PageHeader,
    SectionCard,
    Segmented,
    muted,
    toArabicDigits,
} from "@/components/ui";
import { QueryState } from "@/components/admin";
import { ApiError, api, unwrap } from "@/lib/api";

type Count = Schemas["LandingCount"];
type Period = "7" | "30" | "90";

interface StorePlatformDto {
    platform: string;
    configured: boolean;
    available: boolean;
    statusMessage?: string | null;
    totalDownloads: number;
    periodDownloads: number;
    activeDevices: number;
}

interface StoreAnalyticsDto {
    days: number;
    generatedAtUtc: string;
    totalDownloads: number;
    periodDownloads: number;
    activeDevices: number;
    android: StorePlatformDto;
    ios: StorePlatformDto;
}

const SECTION: Record<string, string> = {
    hero: "أول الصفحة",
    how: "إزاي بيشتغل",
    teams: "الفرق والتحديات",
    venues: "لأصحاب الملاعب",
    faq: "الأسئلة",
    join: "التسجيل",
};
const DEVICE: Record<string, string> = {
    mobile: "موبايل",
    tablet: "تابلت",
    desktop: "كمبيوتر",
};
const SOURCE: Record<string, string> = { direct: "مباشر / من غير مصدر" };
const PLACE: Record<string, string> = {
    hero: "أول الصفحة",
    nav: "القايمة",
    footer: "آخر الصفحة",
    ...SECTION,
};

const pct = (part: number, whole: number) =>
    whole === 0 ? 0 : Math.round((part / whole) * 100);
const pctText = (part: number, whole: number) =>
    `${toArabicDigits(pct(part, whole))}٪`;

/** "how:إزاي بيشتغل" → "إزاي بيشتغل · في «إزاي بيشتغل»". */
function clickLabel(target: string) {
    const i = target.indexOf(":");
    if (i < 0) return { what: target, where: "" };
    return {
        what: target.slice(i + 1) || "—",
        where: PLACE[target.slice(0, i)] ?? target.slice(0, i),
    };
}

function seconds(s: number) {
    if (s < 60) return `${toArabicDigits(s)} ث`;
    return `${toArabicDigits(Math.floor(s / 60))} د ${toArabicDigits(s % 60)} ث`;
}

/**
 * How visitors behave on the landing page: how far they get, where they stop, what they click, where they come from
 * and how many sign up. Anonymous first-party data; nothing here identifies a person.
 */
export default function LandingAnalyticsPage() {
    const [period, setPeriod] = useState<Period>("7");
    const data = useQuery({
        queryKey: ["landing-analytics", period],
        queryFn: () =>
            unwrap(
                api.GET("/api/v1/admin/analytics/landing", {
                    params: { query: { days: Number(period) } },
                }),
            ),
    });

    const stores = useQuery({
        queryKey: ["store-analytics", period],
        retry: false,
        queryFn: () =>
            unwrap(
                (api as any).GET("/api/v1/admin/analytics/stores", {
                    params: { query: { days: Number(period) } },
                }),
            ) as Promise<StoreAnalyticsDto>,
    });

    return (
        <Page>
            <PageHeader
                title="تحليلات صفحة الهبوط"
                sub="الزوار بيوصلوا لحد فين، بيقفوا عند أنهي جزء، بيدوسوا على إيه، وجايين منين. من غير أي بيانات شخصية."
            >
                <Segmented<Period>
                    label="الفترة"
                    value={period}
                    onChange={setPeriod}
                    items={[
                        ["7", "آخر ٧ أيام"],
                        ["30", "آخر ٣٠ يوم"],
                        ["90", "آخر ٩٠ يوم"],
                    ]}
                />
            </PageHeader>

            <StoreDownloadsSection
                data={stores.data}
                isLoading={stores.isLoading}
                isError={stores.isError}
                error={stores.error}
            />

            <QueryState
                query={data}
                isEmpty={(d) => d.visitors === 0}
                emptyTitle="لسه مفيش زيارات"
                emptyDescription="أول ما حد يفتح صفحة الهبوط هتظهر الأرقام هنا."
                emptyIcon="users"
            >
                {(d) => (
                    <>
                        <div className="grid grid-cols-2 lg:grid-cols-4 gap-3">
                            <KpiCard
                                label="الزوار"
                                value={toArabicDigits(d.visitors)}
                                icon={<Users className="size-4" />}
                                tone="navy"
                            />
                            <KpiCard
                                label="سجّلوا"
                                value={toArabicDigits(d.signups)}
                                icon={<UserCheck className="size-4" />}
                                tone="green"
                            />
                            <KpiCard
                                label="نسبة التسجيل"
                                value={`${toArabicDigits((d.conversionRate * 100).toFixed(1))}٪`}
                                hint="من كل الزوار"
                                icon={<MousePointerClick className="size-4" />}
                            />
                            <KpiCard
                                label="الوقت على الصفحة"
                                value={seconds(d.medianEngagedSeconds)}
                                hint="النص (الوسيط) بين الزوار"
                                icon={<Clock className="size-4" />}
                            />
                        </div>

                        <div className="grid lg:grid-cols-2 gap-4">
                            <SectionCard
                                title="وصلوا لحد فين"
                                sub="كام زائر وصل لكل جزء من الصفحة، من فوق لتحت."
                            >
                                <Bars
                                    rows={d.sectionsReached}
                                    total={d.visitors}
                                    label={(k) => SECTION[k] ?? k}
                                    tone="navy"
                                />
                            </SectionCard>
                            <SectionCard
                                title="وقفوا عند"
                                sub="آخر جزء وصله كل زائر قبل ما يمشي. الأكبر هو أكتر مكان الناس بتسيب فيه الصفحة."
                            >
                                <Bars
                                    rows={d.stoppedAt}
                                    total={d.visitors}
                                    label={(k) => SECTION[k] ?? k}
                                    highlightMax
                                    tone="amber"
                                />
                            </SectionCard>
                        </div>

                        <div className="grid lg:grid-cols-2 gap-4">
                            <SectionCard
                                title="نزلوا في الصفحة قد إيه"
                                sub="نسبة الزوار اللي نزلوا للعمق ده أو أكتر."
                            >
                                <Bars
                                    rows={d.scrollDepth}
                                    total={d.visitors}
                                    label={(k) =>
                                        `${toArabicDigits(k)}٪ من الصفحة`
                                    }
                                    tone="green"
                                />
                            </SectionCard>
                            <SectionCard
                                title="الأجهزة"
                                sub="الزوار ونسبة التسجيل على كل جهاز."
                            >
                                <Bars
                                    rows={d.devices}
                                    total={d.visitors}
                                    label={(k) => DEVICE[k] ?? k}
                                    showSignups
                                    multiColor
                                />
                            </SectionCard>
                        </div>

                        <SectionCard
                            title="الزوار كل يوم"
                            sub="مرّر على أي يوم عشان تشوف الزوار والتسجيلات."
                        >
                            <Daily days={d.daily} />
                        </SectionCard>

                        <SectionCard
                            title="بيدوسوا على إيه"
                            sub="الأزرار واللينكات، مرتبة بعدد الزوار اللي داسوا عليها."
                        >
                            {d.topClicks.length === 0 ? (
                                <p className={`text-[13px] ${muted}`}>
                                    لسه محدش داس على حاجة في الفترة دي.
                                </p>
                            ) : (
                                <div className="overflow-x-auto">
                                    <table className="w-full text-[13px]">
                                        <thead
                                            className={`text-right ${muted}`}
                                        >
                                            <tr>
                                                <th className="font-semibold py-2 pe-2">
                                                    الزر / اللينك
                                                </th>
                                                <th className="font-semibold py-2 px-2">
                                                    مكانه
                                                </th>
                                                <th className="font-semibold py-2 px-2">
                                                    زوار داسوا
                                                </th>
                                                <th className="font-semibold py-2 px-2">
                                                    من الزوار
                                                </th>
                                                <th className="font-semibold py-2 ps-2">
                                                    مرات الضغط
                                                </th>
                                            </tr>
                                        </thead>
                                        <tbody>
                                            {d.topClicks.map((c) => {
                                                const l = clickLabel(c.target);
                                                return (
                                                    <tr
                                                        key={c.target}
                                                        className="border-t border-[#EEF0F5]"
                                                    >
                                                        <td className="py-2 pe-2 font-semibold text-start">
                                                            {l.what}
                                                        </td>
                                                        <td
                                                            className={`py-2 px-2 ${muted}`}
                                                        >
                                                            {l.where}
                                                        </td>
                                                        <td className="py-2 px-2 tabular-nums">
                                                            {toArabicDigits(
                                                                c.sessions,
                                                            )}
                                                        </td>
                                                        <td className="py-2 px-2 tabular-nums">
                                                            {pctText(
                                                                c.sessions,
                                                                d.visitors,
                                                            )}
                                                        </td>
                                                        <td
                                                            className={`py-2 ps-2 tabular-nums ${muted}`}
                                                        >
                                                            {toArabicDigits(
                                                                c.clicks,
                                                            )}
                                                        </td>
                                                    </tr>
                                                );
                                            })}
                                        </tbody>
                                    </table>
                                </div>
                            )}
                        </SectionCard>

                        <SectionCard
                            title="جايين منين"
                            sub="المصدر من utm_source في لينك الإعلان، أو الموقع اللي جم منه."
                        >
                            <div className="overflow-x-auto">
                                <table className="w-full text-[13px]">
                                    <thead className={`text-right ${muted}`}>
                                        <tr>
                                            <th className="font-semibold py-2 pe-2">
                                                المصدر
                                            </th>
                                            <th className="font-semibold py-2 px-2">
                                                الزوار
                                            </th>
                                            <th className="font-semibold py-2 px-2">
                                                سجّلوا
                                            </th>
                                            <th className="font-semibold py-2 ps-2">
                                                نسبة التسجيل
                                            </th>
                                        </tr>
                                    </thead>
                                    <tbody>
                                        {d.sources.map((s) => (
                                            <tr
                                                key={s.key}
                                                className="border-t border-[#EEF0F5]"
                                            >
                                                <td className="py-2 pe-2 font-semibold text-start">
                                                    <span
                                                        dir="auto"
                                                        className="inline-block"
                                                    >
                                                        {SOURCE[s.key] ?? s.key}
                                                    </span>
                                                </td>
                                                <td className="py-2 px-2 tabular-nums">
                                                    {toArabicDigits(s.sessions)}
                                                </td>
                                                <td className="py-2 px-2 tabular-nums">
                                                    {toArabicDigits(s.signups)}
                                                </td>
                                                <td className="py-2 ps-2 tabular-nums">
                                                    {pctText(
                                                        s.signups,
                                                        s.sessions,
                                                    )}
                                                </td>
                                            </tr>
                                        ))}
                                    </tbody>
                                </table>
                            </div>
                        </SectionCard>
                    </>
                )}
            </QueryState>
        </Page>
    );
}

const BAR_TONES = {
    navy: { bar: "from-[#0F1B3D] to-[#2B4380]", dot: "bg-[#0F1B3D]" },
    green: { bar: "from-[#1F6B3A] to-[#34A853]", dot: "bg-[#1F6B3A]" },
    amber: { bar: "from-[#D97706] to-[#F59E0B]", dot: "bg-[#D97706]" },
    red: { bar: "from-[#D63B2F] to-[#E86A5F]", dot: "bg-[#D63B2F]" },
} as const;

const MULTI_PALETTE = [
    BAR_TONES.navy,
    BAR_TONES.green,
    BAR_TONES.amber,
    BAR_TONES.red,
];

/** Horizontal bars with smooth mount animation, gradient fills, and hover highlights. */
function Bars({
    rows,
    total,
    label,
    highlightMax = false,
    showSignups = false,
    tone = "navy",
    multiColor = false,
}: {
    rows: Count[];
    total: number;
    label: (key: string) => string;
    highlightMax?: boolean;
    showSignups?: boolean;
    tone?: keyof typeof BAR_TONES;
    multiColor?: boolean;
}) {
    const [mounted, setMounted] = useState(false);
    useEffect(() => {
        const id = requestAnimationFrame(() => setMounted(true));
        return () => cancelAnimationFrame(id);
    }, []);

    const max = Math.max(1, ...rows.map((r) => r.sessions));
    const top = highlightMax
        ? rows.reduce((a, r) => (r.sessions > a ? r.sessions : a), 0)
        : -1;

    return (
        <ul className="flex flex-col gap-2" role="list">
            {rows.map((r, idx) => {
                const name = label(r.key);
                const isTop = r.sessions === top && top > 0;
                const theme = isTop
                    ? BAR_TONES.red
                    : multiColor
                      ? MULTI_PALETTE[idx % MULTI_PALETTE.length]
                      : BAR_TONES[tone];
                const widthPct = mounted ? (r.sessions / max) * 100 : 0;
                const hint = `${name}: ${toArabicDigits(r.sessions)} زائر (${pctText(r.sessions, total)})${showSignups ? `، سجّل ${toArabicDigits(r.signups)}` : ""}`;

                return (
                    <li
                        key={r.key}
                        title={hint}
                        className="group flex flex-col gap-1.5 rounded-xl px-2.5 py-1.5 -mx-2.5 hover:bg-slate-50/90 transition-colors duration-200"
                    >
                        <div className="flex items-center justify-between gap-2 text-[13px]">
                            <div className="flex items-center gap-2 min-w-0">
                                <span
                                    className={`size-2 rounded-full shrink-0 ${theme.dot} transition-transform duration-300 group-hover:scale-125`}
                                    aria-hidden
                                />
                                <span className="font-semibold text-slate-800 truncate">
                                    {name}
                                </span>
                                {isTop && (
                                    <span className="px-1.5 py-0.5 rounded-md bg-red-50 text-[#C7362A] border border-red-100 text-[10px] font-bold">
                                        أعلى تسرب
                                    </span>
                                )}
                            </div>
                            <span
                                className={`tabular-nums text-xs font-semibold shrink-0 ${muted}`}
                            >
                                <strong className="text-slate-900">
                                    {toArabicDigits(r.sessions)}
                                </strong>{" "}
                                · {pctText(r.sessions, total)}
                                {showSignups && (
                                    <span className="ms-1.5 px-1.5 py-0.5 rounded-md bg-emerald-50 text-emerald-800 border border-emerald-100 text-[11px] font-bold">
                                        سجّل {pctText(r.signups, r.sessions)}
                                    </span>
                                )}
                            </span>
                        </div>
                        <div
                            className="h-3 rounded-full bg-[#EEF1F6] overflow-hidden"
                            aria-hidden="true"
                        >
                            <div
                                className={`h-full rounded-full bg-gradient-to-l ${theme.bar} transition-all duration-700 ease-out`}
                                style={{
                                    width: `${widthPct}%`,
                                    transitionDelay: `${idx * 45}ms`,
                                }}
                            />
                        </div>
                    </li>
                );
            })}
        </ul>
    );
}

/** Visitors & signups per day as animated gradient columns with dashed gridlines and floating tooltip. */
function Daily({ days }: { days: Schemas["LandingDay"][] }) {
    const [hover, setHover] = useState<number | null>(null);
    const [mounted, setMounted] = useState(false);
    useEffect(() => {
        const id = requestAnimationFrame(() => setMounted(true));
        return () => cancelAnimationFrame(id);
    }, []);

    const max = Math.max(1, ...days.map((d) => d.visitors));
    const shown = hover === null ? null : days[hover];
    const fmt = (iso: string) =>
        new Date(`${iso}T12:00:00Z`).toLocaleDateString("ar-EG", {
            day: "numeric",
            month: "short",
            timeZone: "UTC",
        });

    return (
        <div className="flex flex-col gap-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
                <p
                    className={`text-[12px] min-h-[18px] font-semibold ${shown ? "text-slate-900" : muted}`}
                    aria-live="polite"
                >
                    {shown
                        ? `${fmt(shown.date)}: ${toArabicDigits(shown.visitors)} زائر، سجّل ${toArabicDigits(shown.signups)}`
                        : "مرّر على أي عمود لعرض التفاصيل"}
                </p>
                <div className="flex items-center gap-3 text-[11px] font-semibold text-slate-600">
                    <span className="inline-flex items-center gap-1.5">
                        <span className="size-2.5 rounded-sm bg-gradient-to-t from-[#0F1B3D] to-[#2B4380]" />
                        الزوار
                    </span>
                    <span className="inline-flex items-center gap-1.5">
                        <span className="size-2.5 rounded-sm bg-gradient-to-t from-[#1F6B3A] to-[#34A853]" />
                        سجّلوا
                    </span>
                </div>
            </div>

            <div className="relative pt-4">
                {/* Horizontal dashed gridlines */}
                <div className="pointer-events-none absolute inset-x-0 top-4 bottom-0 flex flex-col justify-between">
                    <div className="border-b border-dashed border-slate-200/80 flex items-center justify-end">
                        <span className="text-[10px] font-medium text-slate-400 bg-white/80 px-1 -mt-2">
                            {toArabicDigits(max)}
                        </span>
                    </div>
                    <div className="border-b border-dashed border-slate-200/60 flex items-center justify-end">
                        <span className="text-[10px] font-medium text-slate-400 bg-white/80 px-1 -mt-2">
                            {toArabicDigits(Math.round(max / 2))}
                        </span>
                    </div>
                    <div className="border-b border-slate-200" />
                </div>

                <div
                    className="relative flex items-end gap-1 h-[165px] pt-5"
                    role="img"
                    aria-label="عدد الزوار كل يوم"
                    onMouseLeave={() => setHover(null)}
                >
                    {days.map((d, i) => {
                        const visitorH = mounted
                            ? Math.max(
                                  d.visitors ? 4 : 0,
                                  (d.visitors / max) * 100,
                              )
                            : 0;
                        const signupH = mounted
                            ? Math.max(
                                  d.signups ? 4 : 0,
                                  (d.signups / max) * 100,
                              )
                            : 0;
                        const isHovered = hover === i;
                        return (
                            <button
                                key={d.date}
                                type="button"
                                aria-label={`${fmt(d.date)}: ${d.visitors} زائر، ${d.signups} سجّل`}
                                onMouseEnter={() => setHover(i)}
                                onFocus={() => setHover(i)}
                                className="relative flex-1 h-full flex items-end justify-center gap-[2px] group cursor-pointer focus-visible:outline-none"
                            >
                                {isHovered && (
                                    <div className="pointer-events-none absolute -top-6 z-20 whitespace-nowrap rounded-lg bg-slate-900 px-2.5 py-1 text-[11px] font-bold text-white shadow-md">
                                        {fmt(d.date)}:{" "}
                                        {toArabicDigits(d.visitors)} زائر ·{" "}
                                        {toArabicDigits(d.signups)} سجّل
                                    </div>
                                )}
                                <span
                                    className={`w-full max-w-[18px] rounded-t-md bg-gradient-to-t transition-all duration-500 ease-out ${
                                        isHovered
                                            ? "from-[#B92B20] to-[#E86A5F] scale-y-[1.03]"
                                            : "from-[#0F1B3D] to-[#2B4380]"
                                    }`}
                                    style={{
                                        height: `${visitorH}%`,
                                        transitionDelay: `${Math.min(i * 15, 300)}ms`,
                                    }}
                                />
                                {d.signups > 0 && (
                                    <span
                                        className="w-full max-w-[10px] rounded-t-md bg-gradient-to-t from-[#1F6B3A] to-[#34A853] transition-all duration-500 ease-out"
                                        style={{
                                            height: `${signupH}%`,
                                            transitionDelay: `${Math.min(i * 15 + 60, 360)}ms`,
                                        }}
                                    />
                                )}
                            </button>
                        );
                    })}
                </div>
            </div>

            <div
                className={`flex justify-between text-[11px] font-medium ${muted}`}
            >
                <span>{days[0] && fmt(days[0].date)}</span>
                <span>
                    {days.length > 2 &&
                        days[Math.floor(days.length / 2)] &&
                        fmt(days[Math.floor(days.length / 2)].date)}
                </span>
                <span>{days.at(-1) && fmt(days.at(-1)!.date)}</span>
            </div>
        </div>
    );
}

function StoreDownloadsSection({
    data,
    isLoading,
    isError,
    error,
}: {
    data?: StoreAnalyticsDto;
    isLoading: boolean;
    isError: boolean;
    error: unknown;
}) {
    const apple = data?.ios;
    const android = data?.android;
    const errorMessage =
        error instanceof ApiError && error.status === 401
            ? "جلسة الإدارة غير صالحة؛ سجّل الدخول مجددًا."
            : error instanceof Error
              ? error.message
              : "حاول مرة أخرى.";

    return (
        <SectionCard
            title="تحميلات التطبيق من المتاجر (Google Play & App Store)"
            sub={
                data
                    ? `إحصائيات App Store خلال آخر ${toArabicDigits(data.days)} يوم`
                    : "أرقام التحميلات من المتاجر"
            }
        >
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <KpiCard
                    label="App Store (آيفون)"
                    value={
                        apple?.available
                            ? toArabicDigits(apple.totalDownloads)
                            : "قريبًا"
                    }
                    hint={
                        apple?.available
                            ? `خلال الفترة: ${toArabicDigits(apple.periodDownloads)}`
                            : (apple?.statusMessage ??
                              "سيظهر العدد بعد ربط تقارير App Store Connect.")
                    }
                    icon={<Smartphone className="size-4" />}
                    tone="amber"
                />
                <KpiCard
                    label="Google Play (أندرويد)"
                    value={
                        android?.available
                            ? toArabicDigits(android.totalDownloads)
                            : "قريبًا"
                    }
                    hint={
                        android?.available
                            ? `خلال الفترة: ${toArabicDigits(android.periodDownloads)}`
                            : (android?.statusMessage ??
                              "سيظهر العدد بعد ربط تقارير Google Play.")
                    }
                    icon={<Smartphone className="size-4" />}
                    tone="green"
                />
            </div>

            {isLoading && (
                <p className={`text-sm ${muted}`} aria-live="polite">
                    جارٍ تحميل بيانات App Store…
                </p>
            )}
            {isError && (
                <p role="alert" className="text-sm text-red-700">
                    تعذر تحديث بيانات المتاجر: {errorMessage}
                </p>
            )}
        </SectionCard>
    );
}
