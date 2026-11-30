"use client";

import React, { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import type { Schemas } from "@malabak/api-client";
import { Clock, MousePointerClick, UserCheck, Users } from "lucide-react";
import { KpiCard, Page, PageHeader, SectionCard, Segmented, muted, toArabicDigits } from "@/components/ui";
import { QueryState } from "@/components/admin";
import { api, unwrap } from "@/lib/api";

type Count = Schemas["LandingCount"];
type Period = "7" | "30" | "90";

const SECTION: Record<string, string> = {
  hero: "أول الصفحة",
  how: "إزاي بيشتغل",
  teams: "الفرق والتحديات",
  venues: "لأصحاب الملاعب",
  faq: "الأسئلة",
  join: "التسجيل",
};
const DEVICE: Record<string, string> = { mobile: "موبايل", tablet: "تابلت", desktop: "كمبيوتر" };
const SOURCE: Record<string, string> = { direct: "مباشر / من غير مصدر" };
const PLACE: Record<string, string> = { hero: "أول الصفحة", nav: "القايمة", footer: "آخر الصفحة", ...SECTION };

const pct = (part: number, whole: number) => (whole === 0 ? 0 : Math.round((part / whole) * 100));
const pctText = (part: number, whole: number) => `${toArabicDigits(pct(part, whole))}٪`;

/** "how:إزاي بيشتغل" → "إزاي بيشتغل · في «إزاي بيشتغل»". */
function clickLabel(target: string) {
  const i = target.indexOf(":");
  if (i < 0) return { what: target, where: "" };
  return { what: target.slice(i + 1) || "—", where: PLACE[target.slice(0, i)] ?? target.slice(0, i) };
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
    queryFn: () => unwrap(api.GET("/api/v1/admin/analytics/landing", { params: { query: { days: Number(period) } } })),
  });

  return (
    <Page>
      <PageHeader title="تحليلات صفحة الهبوط" sub="الزوار بيوصلوا لحد فين، بيقفوا عند أنهي جزء، بيدوسوا على إيه، وجايين منين. من غير أي بيانات شخصية.">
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

      <QueryState query={data} isEmpty={(d) => d.visitors === 0} emptyTitle="لسه مفيش زيارات" emptyDescription="أول ما حد يفتح صفحة الهبوط هتظهر الأرقام هنا." emptyIcon="users">
        {(d) => (
          <>
            <div className="grid grid-cols-2 lg:grid-cols-4 gap-3">
              <KpiCard label="الزوار" value={toArabicDigits(d.visitors)} icon={<Users className="size-4" />} tone="navy" />
              <KpiCard label="سجّلوا" value={toArabicDigits(d.signups)} icon={<UserCheck className="size-4" />} tone="green" />
              <KpiCard label="نسبة التسجيل" value={`${toArabicDigits((d.conversionRate * 100).toFixed(1))}٪`} hint="من كل الزوار" icon={<MousePointerClick className="size-4" />} />
              <KpiCard label="الوقت على الصفحة" value={seconds(d.medianEngagedSeconds)} hint="النص (الوسيط) بين الزوار" icon={<Clock className="size-4" />} />
            </div>

            <div className="grid lg:grid-cols-2 gap-4">
              <SectionCard title="وصلوا لحد فين" sub="كام زائر وصل لكل جزء من الصفحة، من فوق لتحت.">
                <Bars rows={d.sectionsReached} total={d.visitors} label={(k) => SECTION[k] ?? k} />
              </SectionCard>
              <SectionCard title="وقفوا عند" sub="آخر جزء وصله كل زائر قبل ما يمشي. الأكبر هو أكتر مكان الناس بتسيب فيه الصفحة.">
                <Bars rows={d.stoppedAt} total={d.visitors} label={(k) => SECTION[k] ?? k} highlightMax />
              </SectionCard>
            </div>

            <div className="grid lg:grid-cols-2 gap-4">
              <SectionCard title="نزلوا في الصفحة قد إيه" sub="نسبة الزوار اللي نزلوا للعمق ده أو أكتر.">
                <Bars rows={d.scrollDepth} total={d.visitors} label={(k) => `${toArabicDigits(k)}٪ من الصفحة`} />
              </SectionCard>
              <SectionCard title="الأجهزة" sub="الزوار ونسبة التسجيل على كل جهاز.">
                <Bars rows={d.devices} total={d.visitors} label={(k) => DEVICE[k] ?? k} showSignups />
              </SectionCard>
            </div>

            <SectionCard title="الزوار كل يوم" sub="مرّر على أي يوم عشان تشوف الزوار والتسجيلات.">
              <Daily days={d.daily} />
            </SectionCard>

            <SectionCard title="بيدوسوا على إيه" sub="الأزرار واللينكات، مرتبة بعدد الزوار اللي داسوا عليها.">
              {d.topClicks.length === 0 ? (
                <p className={`text-[13px] ${muted}`}>لسه محدش داس على حاجة في الفترة دي.</p>
              ) : (
                <div className="overflow-x-auto">
                  <table className="w-full text-[13px]">
                    <thead className={`text-right ${muted}`}>
                      <tr>
                        <th className="font-semibold py-2 pe-2">الزر / اللينك</th>
                        <th className="font-semibold py-2 px-2">مكانه</th>
                        <th className="font-semibold py-2 px-2">زوار داسوا</th>
                        <th className="font-semibold py-2 px-2">من الزوار</th>
                        <th className="font-semibold py-2 ps-2">مرات الضغط</th>
                      </tr>
                    </thead>
                    <tbody>
                      {d.topClicks.map((c) => {
                        const l = clickLabel(c.target);
                        return (
                          <tr key={c.target} className="border-t border-[#EEF0F5]">
                            <td className="py-2 pe-2 font-semibold">{l.what}</td>
                            <td className={`py-2 px-2 ${muted}`}>{l.where}</td>
                            <td className="py-2 px-2 tabular-nums">{toArabicDigits(c.sessions)}</td>
                            <td className="py-2 px-2 tabular-nums">{pctText(c.sessions, d.visitors)}</td>
                            <td className={`py-2 ps-2 tabular-nums ${muted}`}>{toArabicDigits(c.clicks)}</td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
              )}
            </SectionCard>

            <SectionCard title="جايين منين" sub="المصدر من utm_source في لينك الإعلان، أو الموقع اللي جم منه.">
              <div className="overflow-x-auto">
                <table className="w-full text-[13px]">
                  <thead className={`text-right ${muted}`}>
                    <tr>
                      <th className="font-semibold py-2 pe-2">المصدر</th>
                      <th className="font-semibold py-2 px-2">الزوار</th>
                      <th className="font-semibold py-2 px-2">سجّلوا</th>
                      <th className="font-semibold py-2 ps-2">نسبة التسجيل</th>
                    </tr>
                  </thead>
                  <tbody>
                    {d.sources.map((s) => (
                      <tr key={s.key} className="border-t border-[#EEF0F5]">
                        <td className="py-2 pe-2 font-semibold" dir="auto">
                          {SOURCE[s.key] ?? s.key}
                        </td>
                        <td className="py-2 px-2 tabular-nums">{toArabicDigits(s.sessions)}</td>
                        <td className="py-2 px-2 tabular-nums">{toArabicDigits(s.signups)}</td>
                        <td className="py-2 ps-2 tabular-nums">{pctText(s.signups, s.sessions)}</td>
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

/** Horizontal bars, one hue, each labelled with its count and share; a hover title repeats the numbers. */
function Bars({
  rows,
  total,
  label,
  highlightMax = false,
  showSignups = false,
}: {
  rows: Count[];
  total: number;
  label: (key: string) => string;
  highlightMax?: boolean;
  showSignups?: boolean;
}) {
  const max = Math.max(1, ...rows.map((r) => r.sessions));
  const top = highlightMax ? rows.reduce((a, r) => (r.sessions > a ? r.sessions : a), 0) : -1;
  return (
    <ul className="flex flex-col gap-2.5" role="list">
      {rows.map((r) => {
        const name = label(r.key);
        const hint = `${name}: ${toArabicDigits(r.sessions)} زائر (${pctText(r.sessions, total)})${showSignups ? `، سجّل ${toArabicDigits(r.signups)}` : ""}`;
        return (
          <li key={r.key} title={hint} className="flex flex-col gap-1">
            <div className="flex items-baseline justify-between gap-2 text-[13px]">
              <span className="font-semibold text-slate-800">{name}</span>
              <span className={`tabular-nums ${muted}`}>
                {toArabicDigits(r.sessions)} · {pctText(r.sessions, total)}
                {showSignups && ` · سجّل ${pctText(r.signups, r.sessions)}`}
              </span>
            </div>
            <div className="h-2.5 rounded-full bg-[#EEF1F6] overflow-hidden" aria-hidden="true">
              <div
                className={`h-full rounded-full ${r.sessions === top && top > 0 ? "bg-brand-red" : "bg-navy-900"}`}
                style={{ width: `${(r.sessions / max) * 100}%` }}
              />
            </div>
          </li>
        );
      })}
    </ul>
  );
}

/** Visitors per day as columns; hovering a day shows its visitors and sign-ups. */
function Daily({ days }: { days: Schemas["LandingDay"][] }) {
  const [hover, setHover] = useState<number | null>(null);
  const max = Math.max(1, ...days.map((d) => d.visitors));
  const shown = hover === null ? null : days[hover];
  const fmt = (iso: string) => new Date(`${iso}T12:00:00Z`).toLocaleDateString("ar-EG", { day: "numeric", month: "short", timeZone: "UTC" });
  return (
    <div className="flex flex-col gap-2">
      <p className={`text-[12px] min-h-[18px] ${muted}`} aria-live="polite">
        {shown ? `${fmt(shown.date)}: ${toArabicDigits(shown.visitors)} زائر، سجّل ${toArabicDigits(shown.signups)}` : " "}
      </p>
      <div className="flex items-end gap-[2px] h-[140px]" role="img" aria-label="عدد الزوار كل يوم" onMouseLeave={() => setHover(null)}>
        {days.map((d, i) => (
          <button
            key={d.date}
            type="button"
            aria-label={`${fmt(d.date)}: ${d.visitors} زائر، ${d.signups} سجّل`}
            onMouseEnter={() => setHover(i)}
            onFocus={() => setHover(i)}
            className="flex-1 h-full flex items-end justify-center group"
          >
            <span
              className={`w-full max-w-[28px] rounded-t-[4px] ${hover === i ? "bg-brand-red" : "bg-navy-900"}`}
              style={{ height: `${Math.max(d.visitors ? 3 : 0, (d.visitors / max) * 100)}%` }}
            />
          </button>
        ))}
      </div>
      <div className={`flex justify-between text-[11px] ${muted}`}>
        <span>{days[0] && fmt(days[0].date)}</span>
        <span>{days.at(-1) && fmt(days.at(-1)!.date)}</span>
      </div>
    </div>
  );
}
