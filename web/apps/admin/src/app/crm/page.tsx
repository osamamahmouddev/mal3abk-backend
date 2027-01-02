"use client";

import React, { useEffect, useMemo, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import type { Schemas } from "@malabak/api-client";
import { Activity, ArrowUpRight, CalendarClock, Download, MapPin, MessageCircle, NotebookPen, Phone, PhoneCall, Plus, UserPlus, Users } from "lucide-react";
import { Page, PageHeader, Pill, ReasonModal, type ReasonRequest, SearchBox, btnOutline, btnPrimary, btnSmall, card, muted, toArabicDigits } from "@/components/ui";
import { Drawer, Field, QueryState, Section, TextInput, fmtDate, fmtDateTime, useNotice } from "@/components/admin";
import { api, unwrap } from "@/lib/api";
import { TrashButton } from "@/components/TrashButton";

type Contact = Schemas["CrmContactItem"];
type StageKey = "New" | "Contacted" | "Interested" | "Onboarding" | "Active" | "Lost";

/** Stage names as the API reports them, with their number for updates and how the board shows them. */
const STAGES: { key: StageKey; value: Schemas["CrmStage"]; label: string; dot: string }[] = [
  { key: "New", value: 0, label: "جديد", dot: "bg-slate-400" },
  { key: "Contacted", value: 1, label: "اتكلمنا", dot: "bg-sky-500" },
  { key: "Interested", value: 2, label: "مهتم", dot: "bg-amber-500" },
  { key: "Onboarding", value: 3, label: "بيتجهز", dot: "bg-violet-500" },
  { key: "Active", value: 4, label: "شغّال معانا", dot: "bg-emerald-500" },
  { key: "Lost", value: 5, label: "مش مهتم", dot: "bg-rose-400" },
];
const STAGE = Object.fromEntries(STAGES.map((s) => [s.key, s])) as Record<StageKey, (typeof STAGES)[number]>;
const SOURCE: Record<string, string> = { Manual: "إضافة يدوي", Waitlist: "قائمة الانتظار", Referral: "ترشيح", Event: "فعالية", ExternalVenue: "ملعب من ماتشات الفرق" };
/** CrmSource.ExternalVenue: a pitch outside Malabak where teams played their matches. */
const EXTERNAL_VENUE_SOURCE: Schemas["CrmSource"] = 4;

type ExternalVenue = Schemas["AdminExternalVenueItem"];
type Prefill = { venueName: string; phone: string; source: Schemas["CrmSource"] };
const NOTE_KIND: Record<string, string> = { Note: "ملاحظة", Call: "مكالمة", StageChange: "تغيير مرحلة" };

const cairoDate = (iso: string | Date) => new Date(iso).toLocaleDateString("en-CA", { timeZone: "Africa/Cairo" });
/** A follow-up is a day, kept as Cairo midday so it never slips to the day before or after. */
const followUpIso = (date: string) => (date ? new Date(`${date}T12:00:00+02:00`).toISOString() : null);

function followUpState(iso?: string | null): { label: string; tone: "bad" | "warn" | "neutral" } | null {
  if (!iso) return null;
  const today = cairoDate(new Date());
  const day = cairoDate(iso);
  if (day < today) return { label: `متأخر من ${fmtDate(iso)}`, tone: "bad" };
  if (day === today) return { label: "متابعة النهارده", tone: "warn" };
  return { label: `متابعة ${fmtDate(iso)}`, tone: "neutral" };
}

const whatsapp = (phone: string) => `https://wa.me/${phone.replace(/\D/g, "")}`;

/** Which part of the board is shown: one region, every contact, or the contacts with no region yet. */
const ALL = "__all";
const NONE = "__none";
const REGION_KEY = "crm-region";

function regionQuery(region: string) {
  if (region === ALL) return {};
  if (region === NONE) return { unassigned: true };
  return { region };
}

function readSavedRegion(): string | null {
  try {
    return window.localStorage.getItem(REGION_KEY);
  } catch {
    return null;
  }
}

function saveRegion(region: string) {
  try {
    window.localStorage.setItem(REGION_KEY, region);
  } catch {
    // Remembering the tab is a convenience only.
  }
}

/** The platform team's CRM for venues: who they talk to, where each one stands, and when to call back. */
export default function CrmPage() {
  const queryClient = useQueryClient();
  const notice = useNotice();
  const [search, setSearch] = useState("");
  const [q, setQ] = useState("");
  const [dueOnly, setDueOnly] = useState(false);
  const [showLost, setShowLost] = useState(false);
  const [selected, setSelected] = useState<string | null>(null);
  const [adding, setAdding] = useState<Prefill | null | false>(false);
  const [showExternal, setShowExternal] = useState(false);
  const [region, setRegion] = useState<string | null>(null);
  const [newRegions, setNewRegions] = useState<string[]>([]);
  const [namingRegion, setNamingRegion] = useState(false);
  const [activityMetric, setActivityMetric] = useState<"calls" | "contactsAdded">("calls");

  useEffect(() => {
    const t = setTimeout(() => setQ(search.trim()), 300);
    return () => clearTimeout(t);
  }, [search]);

  const regions = useQuery({ queryKey: ["crm-regions"], queryFn: () => unwrap(api.GET("/api/v1/admin/crm/regions")) });

  // Regions with contacts, then any the team just named and has not filled yet.
  const regionNames = useMemo(() => {
    const names = (regions.data?.items ?? []).map((r) => r.name);
    return [...names, ...newRegions.filter((n) => !names.includes(n))];
  }, [regions.data, newRegions]);

  // Open on the tab used last time, else the biggest region.
  const regionItems = useMemo(() => regions.data?.items ?? [], [regions.data]);
  const unassigned = regions.data?.unassigned ?? 0;

  useEffect(() => {
    if (region !== null) return;
    // If the regions cannot be read, the whole board is still shown.
    if (regions.isError) {
      setRegion(ALL);
      return;
    }
    if (!regions.data) return;
    const saved = readSavedRegion();
    const valid = saved && (saved === ALL || (saved === NONE && unassigned > 0) || regionNames.includes(saved));
    setRegion(valid ? saved : (regionNames[0] ?? ALL));
  }, [region, regions.data, regions.isError, regionNames, unassigned]);

  const pick = (value: string) => {
    setRegion(value);
    saveRegion(value);
  };

  const current = region ?? ALL;
  const summary = useQuery({
    queryKey: ["crm-summary", current],
    enabled: region !== null,
    queryFn: () => unwrap(api.GET("/api/v1/admin/crm/summary", { params: { query: regionQuery(current) } })),
  });
  const contacts = useQuery({
    queryKey: ["crm-contacts", current, q, dueOnly],
    enabled: region !== null,
    queryFn: () =>
      unwrap(api.GET("/api/v1/admin/crm/contacts", { params: { query: { ...regionQuery(current), q: q || undefined, due: dueOnly || undefined, pageSize: 100 } } })),
  });

  const importWaitlist = useMutation({
    mutationFn: () => unwrap(api.POST("/api/v1/admin/crm/import-waitlist")),
    onSuccess: async (r) => {
      notice.ok(r.imported ? `اتضاف ${toArabicDigits(r.imported)} صاحب ملعب من قائمة الانتظار.` : "كل أصحاب الملاعب في قائمة الانتظار موجودين بالفعل.");
      await queryClient.invalidateQueries({ queryKey: ["crm-summary"] });
      await queryClient.invalidateQueries({ queryKey: ["crm-contacts"] });
      await queryClient.invalidateQueries({ queryKey: ["crm-regions"] });
    },
    onError: notice.fail,
  });

  const columns = useMemo(() => {
    const items = contacts.data?.items ?? [];
    return STAGES.filter((s) => showLost || s.key !== "Lost").map((s) => ({ ...s, items: items.filter((c) => c.stage === s.key) }));
  }, [contacts.data, showLost]);

  const s = summary.data;
  const waiting = s?.waitlistNotImported ?? 0;

  return (
    <Page>
      <PageHeader title="متابعة الملاعب" sub="كل ملعب بنكلمه: وصل لفين، اتقال إيه، وإمتى نكلمه تاني.">
        <div className="flex flex-wrap gap-2">
          {waiting > 0 && (
            <button type="button" className={btnOutline} disabled={importWaitlist.isPending} onClick={() => importWaitlist.mutate()}>
              <Download className="size-4" />
              {importWaitlist.isPending ? "جاري…" : `استيراد ${toArabicDigits(waiting)} من قائمة الانتظار`}
            </button>
          )}
          <button type="button" className={btnOutline} onClick={() => setShowExternal(true)}>
            <MapPin className="size-4" />
            ملاعب الفرق
          </button>
          <button type="button" className={btnPrimary} onClick={() => setAdding(null)}>
            <UserPlus className="size-4" />
            عميل جديد
          </button>
        </div>
      </PageHeader>
      {notice.node}

      <div className="flex flex-wrap items-center gap-1.5" role="tablist" aria-label="المناطق">
        {regionNames.map((name) => (
          <RegionTab key={name} active={current === name} onClick={() => pick(name)} label={name} count={regionItems.find((r) => r.name === name)?.count ?? 0} />
        ))}
        {unassigned > 0 && <RegionTab active={current === NONE} onClick={() => pick(NONE)} label="من غير منطقة" count={unassigned} />}
        <RegionTab active={current === ALL} onClick={() => pick(ALL)} label="الكل" count={regionItems.reduce((n, r) => n + r.count, 0) + unassigned} />
        <button type="button" onClick={() => setNamingRegion(true)} className={`${btnSmall} border border-dashed border-slate-300 text-slate-600`}>
          <Plus className="size-3.5" />
          منطقة جديدة
        </button>
      </div>

      <ActivityPanel summary={s} metric={activityMetric} onMetricChange={setActivityMetric} />

      <div className="flex items-center gap-2 pt-1">
        <div className="h-px flex-1 bg-[#E4E7EC]" />
        <span className="text-xs font-bold text-slate-500">توزيع العملاء حسب المرحلة</span>
        <div className="h-px flex-1 bg-[#E4E7EC]" />
      </div>
      <div className="grid grid-cols-2 sm:grid-cols-3 xl:grid-cols-6 gap-2">
        {STAGES.map((st) => (
          <div key={st.key} className={`${card} group rounded-2xl px-3.5 py-3 flex flex-col gap-1.5 hover:-translate-y-0.5 hover:shadow-md`}>
            <span className="flex items-center gap-1.5 text-[12px] font-semibold text-slate-600">
              <span className={`size-2 rounded-full ${st.dot}`} aria-hidden />
              {st.label}
            </span>
            <div className="flex items-end justify-between gap-2">
              <strong className="text-[25px] leading-none font-extrabold tracking-tight text-slate-900">{toArabicDigits(s?.byStage?.[st.key] ?? 0)}</strong>
              <span className={`text-[11px] font-medium ${muted}`}>عميل</span>
            </div>
          </div>
        ))}
      </div>

      <div className="flex flex-wrap items-center gap-2">
        <SearchBox value={search} onChange={setSearch} placeholder="اسم، ملعب، منطقة أو رقم موبايل" className="flex-1 min-w-[220px]" />
        <button
          type="button"
          aria-pressed={dueOnly}
          onClick={() => setDueOnly((v) => !v)}
          className={`${btnOutline} ${dueOnly ? "!bg-[#FEF3D6] !border-[#D9A21B] !text-[#7A4D00]" : ""}`}
        >
          <CalendarClock className="size-4" />
          متابعات النهارده {s ? `(${toArabicDigits(s.followUpsDue)})` : ""}
        </button>
        <label className="flex items-center gap-2 text-[13px] font-semibold text-slate-700 cursor-pointer">
          <input type="checkbox" checked={showLost} onChange={(e) => setShowLost(e.target.checked)} className="size-4 accent-brand-red" />
          إظهار «مش مهتم»
        </label>
      </div>

      <QueryState
        query={contacts}
        isEmpty={(d) => d.total === 0 && !q && !dueOnly}
        emptyTitle={current === ALL || current === NONE ? "لسه مفيش عملاء" : `لسه مفيش عملاء في ${current}`}
        emptyDescription="ضيف أول صاحب ملعب بتكلمه، أو استورد اللي سابوا رقمهم في صفحة الهبوط."
        emptyIcon="users"
        emptyAction={{ label: "عميل جديد", onClick: () => setAdding(null) }}
      >
        {() => (
          <div className="flex gap-3 overflow-x-auto pb-2 snap-x">
            {columns.map((col) => (
              <section key={col.key} aria-label={col.label} className="snap-start shrink-0 w-[260px] flex flex-col gap-2 rounded-2xl bg-white/60 border border-[#E4E7EC] p-2.5">
                <header className="flex items-center justify-between px-1">
                  <span className="flex items-center gap-1.5 text-[13px] font-bold text-slate-800">
                    <span className={`size-2 rounded-full ${col.dot}`} aria-hidden />
                    {col.label}
                  </span>
                  <span className={`text-[12px] ${muted}`}>{toArabicDigits(col.items.length)}</span>
                </header>
                {col.items.length === 0 && <p className={`text-[12px] ${muted} px-1 py-3 text-center`}>مفيش حد هنا</p>}
                {col.items.map((c) => (
                  <ContactCard key={c.id} contact={c} showRegion={current === ALL} onOpen={() => setSelected(c.id)} />
                ))}
              </section>
            ))}
          </div>
        )}
      </QueryState>

      {adding !== false && (
        <NewContactDrawer
          regions={regionNames}
          defaultRegion={current === ALL || current === NONE ? "" : current}
          prefill={adding}
          onClose={() => setAdding(false)}
          onCreated={(id) => {
            setAdding(false);
            setSelected(id);
          }}
        />
      )}
      <ContactDrawer key={selected ?? "closed"} contactId={selected} regions={regionNames} onClose={() => setSelected(null)} />
      <ExternalVenuesDrawer
        open={showExternal}
        onClose={() => setShowExternal(false)}
        onAdd={(v) => {
          setShowExternal(false);
          setAdding({ venueName: v.name, phone: v.phoneNumber, source: EXTERNAL_VENUE_SOURCE });
        }}
      />
      {namingRegion && (
        <NewRegionModal
          onClose={() => setNamingRegion(false)}
          onAdd={(name) => {
            setNamingRegion(false);
            setNewRegions((list) => (list.includes(name) ? list : [...list, name]));
            pick(name);
          }}
        />
      )}
    </Page>
  );
}

function ActivityPanel({
  summary,
  metric,
  onMetricChange,
}: {
  summary?: Schemas["CrmSummary"];
  metric: "calls" | "contactsAdded";
  onMetricChange: (metric: "calls" | "contactsAdded") => void;
}) {
  const activity = summary?.activity ?? [];
  const values = activity.map((point) => point[metric]);
  const max = Math.max(1, ...values);
  const total = values.reduce((sum, value) => sum + value, 0);
  const today = values.at(-1) ?? 0;
  const width = 640;
  const height = 132;
  const baseline = height - 14;
  const coords = values.map((value, index) => ({
    x: values.length <= 1 ? width / 2 : 16 + (index * (width - 32)) / (values.length - 1),
    y: baseline - Math.max(8, (value / max) * (height - 36)),
  }));
  const wave = coords.length
    ? `M 0 ${baseline} L ${coords[0].x} ${coords[0].y} ${coords.slice(1).map((point, index) => {
        const previous = coords[index];
        const midX = (previous.x + point.x) / 2;
        return `C ${midX} ${previous.y}, ${midX} ${point.y}, ${point.x} ${point.y}`;
      }).join(" ")} L ${width} ${baseline} Z`
    : `M 0 ${baseline} L ${width} ${baseline} Z`;

  return (
    <section className="relative overflow-hidden rounded-[24px] border border-[#DCE4F0] bg-[linear-gradient(115deg,#fff_0%,#fff_56%,#F2F6FF_100%)] p-4 sm:p-5 shadow-[0_12px_34px_-26px_rgba(15,27,61,0.55)]">
      <div className="pointer-events-none absolute -left-10 -top-20 size-56 rounded-full bg-blue-100/50 blur-3xl" />
      <div className="relative flex flex-wrap items-start justify-between gap-4">
        <div>
          <div className="mb-1 flex items-center gap-2 text-[12px] font-bold text-slate-500">
            <span className="grid size-7 place-items-center rounded-lg bg-navy-900 text-white"><Activity className="size-3.5" /></span>
            نبض الـCRM <span className="text-slate-300">/</span> آخر ٧ أيام
          </div>
          <div className="flex flex-wrap items-end gap-x-2 gap-y-1">
            <strong className="text-[30px] leading-none tracking-tight text-slate-950">{toArabicDigits(today)}</strong>
            <span className="pb-0.5 text-sm font-semibold text-slate-600">{metric === "calls" ? "مكالمة النهارده" : "عميل جديد النهارده"}</span>
            <span className="mb-0.5 inline-flex items-center gap-1 rounded-full bg-emerald-50 px-2 py-1 text-[11px] font-bold text-emerald-700">
              <ArrowUpRight className="size-3" /> {toArabicDigits(total)} خلال الأسبوع
            </span>
          </div>
        </div>
        <div className="flex rounded-xl border border-slate-200 bg-white/85 p-1 shadow-sm" role="group" aria-label="اختيار النشاط المعروض">
          <button type="button" aria-pressed={metric === "calls"} onClick={() => onMetricChange("calls")} className={`rounded-lg px-3 py-2 text-xs font-bold transition-all ${metric === "calls" ? "bg-navy-900 text-white shadow-sm" : "text-slate-600 hover:bg-slate-50"}`}>
            <span className="inline-flex items-center gap-1.5"><PhoneCall className="size-3.5" /> المكالمات</span>
          </button>
          <button type="button" aria-pressed={metric === "contactsAdded"} onClick={() => onMetricChange("contactsAdded")} className={`rounded-lg px-3 py-2 text-xs font-bold transition-all ${metric === "contactsAdded" ? "bg-navy-900 text-white shadow-sm" : "text-slate-600 hover:bg-slate-50"}`}>
            <span className="inline-flex items-center gap-1.5"><UserPlus className="size-3.5" /> العملاء الجدد</span>
          </button>
        </div>
      </div>
      <div className="relative mt-4 h-[124px] w-full overflow-hidden rounded-xl bg-white/60" aria-label={`النشاط اليومي: ${values.map(toArabicDigits).join("، ")}`} role="img">
        <svg viewBox={`0 0 ${width} ${height}`} preserveAspectRatio="none" className="absolute inset-0 h-full w-full">
          <defs>
            <linearGradient id="crm-wave-fill" x1="0" y1="0" x2="0" y2="1">
              <stop offset="0%" stopColor={metric === "calls" ? "#6679DD" : "#26A37A"} stopOpacity=".42" />
              <stop offset="100%" stopColor={metric === "calls" ? "#6679DD" : "#26A37A"} stopOpacity=".025" />
            </linearGradient>
          </defs>
          {[0.34, 0.68].map((ratio) => <line key={ratio} x1="0" x2={width} y1={baseline * ratio} y2={baseline * ratio} stroke="#D9E1ED" strokeDasharray="3 7" />)}
          <path d={wave} fill="url(#crm-wave-fill)" className="transition-all duration-500" />
          {coords.map((point, index) => <circle key={activity[index]?.date ?? index} cx={point.x} cy={point.y} r="3.8" fill={metric === "calls" ? "#5266CF" : "#17865F"} stroke="white" strokeWidth="2" />)}
        </svg>
      </div>
      <div className="mt-2 grid grid-cols-7 text-center text-[10px] font-medium text-slate-500">
        {activity.map((point) => <span key={point.date}>{new Date(`${point.date}T12:00:00`).toLocaleDateString("ar-EG", { weekday: "short" })}</span>)}
      </div>
    </section>
  );
}

function RegionTab({ label, count, active, onClick }: { label: string; count: number; active: boolean; onClick: () => void }) {
  return (
    <button
      type="button"
      role="tab"
      aria-selected={active}
      onClick={onClick}
      className={`min-h-[36px] px-3 rounded-[10px] text-[13px] font-semibold border inline-flex items-center gap-1.5 transition-all ${
        active ? "bg-navy-900 text-white border-navy-900" : "bg-white border-[#C9CFD9] hover:bg-slate-50 cursor-pointer"
      }`}
    >
      <MapPin className="size-3.5" aria-hidden />
      {label}
      <span className={active ? "text-white/70" : "text-slate-400"}>{toArabicDigits(count)}</span>
    </button>
  );
}

/** Names a region that has no contacts yet; it becomes a tab and new contacts added there go to it. */
function NewRegionModal({ onClose, onAdd }: { onClose: () => void; onAdd: (name: string) => void }) {
  const [name, setName] = useState("");
  const clean = name.trim();
  return (
    <div className="fixed inset-0 z-50 bg-[rgba(10,19,48,0.5)] backdrop-blur-sm animate-fade-in flex items-center justify-center p-4">
      <form
        role="dialog"
        aria-modal="true"
        aria-labelledby="region-title"
        className="bg-white rounded-[20px] p-6 w-full max-w-[400px] flex flex-col gap-3 animate-modal-in shadow-2xl"
        onSubmit={(e) => {
          e.preventDefault();
          if (clean) onAdd(clean);
        }}
      >
        <h2 id="region-title" className="text-[19px] font-bold">
          منطقة جديدة
        </h2>
        <p className={`text-sm ${muted} leading-[1.7]`}>هتظهر كتبويب، وأي عميل تضيفه وانت فيها هيتسجل عليها.</p>
        <TextInput autoFocus value={name} maxLength={60} onChange={(e) => setName(e.target.value)} placeholder="مثلاً مايو" aria-label="اسم المنطقة" />
        <div className="flex gap-2 justify-end">
          <button type="button" onClick={onClose} className={btnOutline}>
            رجوع
          </button>
          <button type="submit" disabled={!clean} className={btnPrimary}>
            إضافة
          </button>
        </div>
      </form>
    </div>
  );
}

/** Lets the team pick a region already in use or type a new one. */
function RegionInput({ id, regions, ...props }: { id: string; regions: string[] } & React.InputHTMLAttributes<HTMLInputElement>) {
  return (
    <>
      <TextInput list={id} maxLength={60} {...props} />
      <datalist id={id}>
        {regions.map((r) => (
          <option key={r} value={r} />
        ))}
      </datalist>
    </>
  );
}

function ContactCard({ contact: c, showRegion, onOpen }: { contact: Contact; showRegion: boolean; onOpen: () => void }) {
  const due = followUpState(c.nextFollowUpAtUtc);
  return (
    <button
      type="button"
      onClick={onOpen}
      className="text-right bg-white rounded-xl border border-[#E4E7EC] p-3 flex flex-col gap-1.5 hover:border-slate-400 hover:shadow-sm transition-all cursor-pointer"
    >
      <strong className="text-[14px] text-slate-900 truncate">{c.name}</strong>
      {(c.venueName || c.area) && <span className={`text-[12px] ${muted} truncate`}>{[c.venueName, c.area].filter(Boolean).join(" · ")}</span>}
      {showRegion && c.region && (
        <span className="text-[11px] text-slate-500 inline-flex items-center gap-1">
          <MapPin className="size-3" aria-hidden />
          {c.region}
        </span>
      )}
      <span dir="ltr" className="text-[12px] text-slate-500 text-right font-mono">{c.phone}</span>
      <div className="flex flex-wrap gap-1">
        {due && <Pill tone={due.tone}>{due.label}</Pill>}
        {c.source === "Waitlist" && <Pill tone="navy">قائمة الانتظار</Pill>}
      </div>
    </button>
  );
}

function NewContactDrawer({
  regions,
  defaultRegion,
  prefill,
  onClose,
  onCreated,
}: {
  regions: string[];
  defaultRegion: string;
  prefill?: Prefill | null;
  onClose: () => void;
  onCreated: (id: string) => void;
}) {
  const queryClient = useQueryClient();
  const notice = useNotice();
  const [form, setForm] = useState({
    name: "",
    phone: prefill?.phone ?? "",
    venueName: prefill?.venueName ?? "",
    area: "",
    region: defaultRegion,
    followUp: "",
  });
  const set = (k: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [k]: e.target.value });

  const create = useMutation({
    mutationFn: () =>
      unwrap(
        api.POST("/api/v1/admin/crm/contacts", {
          body: {
            name: form.name.trim(),
            phone: form.phone.trim(),
            venueName: form.venueName.trim() || null,
            area: form.area.trim() || null,
            region: form.region.trim() || null,
            nextFollowUpAtUtc: followUpIso(form.followUp),
            source: prefill?.source,
          },
        }),
      ),
    onSuccess: async (d) => {
      await queryClient.invalidateQueries({ queryKey: ["crm-summary"] });
      await queryClient.invalidateQueries({ queryKey: ["crm-contacts"] });
      await queryClient.invalidateQueries({ queryKey: ["crm-regions"] });
      onCreated(d.contact.id);
    },
    onError: notice.fail,
  });

  return (
    <Drawer title="عميل جديد" open onClose={onClose}>
      {notice.node}
      <form
        className="flex flex-col gap-3"
        onSubmit={(e) => {
          e.preventDefault();
          create.mutate();
        }}
      >
        <Field label="الاسم">
          <TextInput value={form.name} onChange={set("name")} maxLength={120} placeholder="مثلاً كابتن أحمد" required />
        </Field>
        <Field label="رقم الموبايل">
          <TextInput value={form.phone} onChange={set("phone")} dir="ltr" inputMode="tel" placeholder="01xxxxxxxxx" required />
        </Field>
        <Field label="المنطقة الكبيرة">
          <RegionInput id="crm-new-regions" regions={regions} value={form.region} onChange={set("region")} placeholder="مثلاً حلوان أو مايو" required />
        </Field>
        <div className="grid grid-cols-2 gap-2">
          <Field label="اسم الملعب (اختياري)">
            <TextInput value={form.venueName} onChange={set("venueName")} maxLength={160} />
          </Field>
          <Field label="الحي (اختياري)">
            <TextInput value={form.area} onChange={set("area")} maxLength={120} />
          </Field>
        </div>
        <Field label="نكلمه تاني يوم (اختياري)">
          <TextInput type="date" value={form.followUp} onChange={set("followUp")} />
        </Field>
        <button type="submit" className={btnPrimary} disabled={create.isPending || !form.name.trim() || !form.phone.trim() || !form.region.trim()}>
          <Plus className="size-4" />
          {create.isPending ? "جاري…" : "إضافة"}
        </button>
      </form>
    </Drawer>
  );
}

/** Pitches outside Malabak where teams played: owners the venue team can call, busiest first. */
function ExternalVenuesDrawer({ open, onClose, onAdd }: { open: boolean; onClose: () => void; onAdd: (venue: ExternalVenue) => void }) {
  const [search, setSearch] = useState("");
  const [q, setQ] = useState("");

  useEffect(() => {
    const t = setTimeout(() => setQ(search.trim()), 300);
    return () => clearTimeout(t);
  }, [search]);

  const venues = useQuery({
    queryKey: ["crm-external-venues", q],
    enabled: open,
    queryFn: () => unwrap(api.GET("/api/v1/admin/crm/external-venues", { params: { query: { q: q || undefined, pageSize: 100 } } })),
  });

  return (
    <Drawer title="ملاعب الفرق برّه ملعبك" open={open} onClose={onClose}>
      <p className={`text-[13px] ${muted}`}>ملاعب الفرق اتفقت تلعب فيها وهي مش على ملعبك. الأكتر استخدامًا فوق: دول أول ناس نكلمهم.</p>
      <SearchBox value={search} onChange={setSearch} placeholder="اسم الملعب أو رقمه" />
      <QueryState
        query={venues}
        isEmpty={(d) => d.total === 0}
        emptyTitle={q ? "مفيش ملعب بالاسم أو الرقم ده" : "لسه مفيش فرق لعبت برّه ملعبك"}
        emptyDescription="أول ما فريقين يتفقوا على ملعب مش على ملعبك، هيظهر هنا."
        emptyIcon="users"
      >
        {(d) => (
          <ul className="flex flex-col gap-2">
            {d.items.map((v) => (
              <li key={v.phoneNumber} className={`${card} rounded-2xl p-3 flex flex-col gap-1.5`}>
                <div className="flex items-start justify-between gap-2">
                  <strong className="text-[14px] text-slate-900">{v.name}</strong>
                  {v.inCrm ? <Pill tone="ok">في المتابعة</Pill> : null}
                </div>
                <span className={`text-[12px] ${muted} flex items-center gap-1`}>
                  <Users className="size-3.5" />
                  {toArabicDigits(v.matchCount)} ماتش · {toArabicDigits(v.teamCount)} فريق · آخر ماتش {fmtDate(v.lastMatchUtc)}
                </span>
                <div className="flex flex-wrap items-center gap-2">
                  <a className={`${btnSmall} border border-slate-200`} href={`tel:${v.phoneNumber}`} dir="ltr">
                    <PhoneCall className="size-3.5" />
                    {v.phoneNumber}
                  </a>
                  <a
                    className={`${btnSmall} border border-slate-200`}
                    href={`https://www.google.com/maps/search/?api=1&query=${v.latitude},${v.longitude}`}
                    target="_blank"
                    rel="noreferrer"
                  >
                    <MapPin className="size-3.5" />
                    الخريطة
                  </a>
                  {!v.inCrm && (
                    <button type="button" className={`${btnSmall} !bg-brand-red !border-brand-red !text-white hover:!bg-brand-red-hover`} onClick={() => onAdd(v)}>
                      <UserPlus className="size-3.5" />
                      أضف للمتابعة
                    </button>
                  )}
                </div>
              </li>
            ))}
          </ul>
        )}
      </QueryState>
    </Drawer>
  );
}

function ContactDrawer({ contactId, regions, onClose }: { contactId: string | null; regions: string[]; onClose: () => void }) {
  const queryClient = useQueryClient();
  const notice = useNotice();
  const [reason, setReason] = useState<ReasonRequest | null>(null);
  const [note, setNote] = useState("");
  const [form, setForm] = useState({ name: "", phone: "", venueName: "", area: "", region: "", followUp: "" });

  useEffect(() => {
    if (!contactId) return;
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") onClose();
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [contactId, onClose]);

  const detail = useQuery({
    queryKey: ["crm-contact", contactId],
    enabled: !!contactId,
    queryFn: () => unwrap(api.GET("/api/v1/admin/crm/contacts/{id}", { params: { path: { id: contactId! } } })),
  });

  useEffect(() => {
    const c = detail.data?.contact;
    if (!c) return;
    setForm({
      name: c.name,
      phone: c.phone,
      venueName: c.venueName ?? "",
      area: c.area ?? "",
      region: c.region ?? "",
      followUp: c.nextFollowUpAtUtc ? cairoDate(c.nextFollowUpAtUtc) : "",
    });
  }, [detail.data]);

  const refresh = async () => {
    await queryClient.invalidateQueries({ queryKey: ["crm-contact", contactId] });
    await queryClient.invalidateQueries({ queryKey: ["crm-contacts"] });
    await queryClient.invalidateQueries({ queryKey: ["crm-summary"] });
    await queryClient.invalidateQueries({ queryKey: ["crm-regions"] });
  };

  const save = useMutation({
    mutationFn: () =>
      unwrap(
        api.PUT("/api/v1/admin/crm/contacts/{id}", {
          params: { path: { id: contactId! } },
          body: {
            name: form.name.trim(),
            phone: form.phone.trim(),
            venueName: form.venueName.trim() || null,
            area: form.area.trim() || null,
            region: form.region.trim() || null,
            nextFollowUpAtUtc: followUpIso(form.followUp),
            assignedToUserId: detail.data?.contact.assignedToUserId ?? null,
          },
        }),
      ),
    onSuccess: async () => {
      notice.ok("اتحفظت البيانات.");
      await refresh();
    },
    onError: notice.fail,
  });

  const move = useMutation({
    mutationFn: (input: { stage: Schemas["CrmStage"]; reason?: string }) =>
      unwrap(api.POST("/api/v1/admin/crm/contacts/{id}/stage", { params: { path: { id: contactId! } }, body: { stage: input.stage, reason: input.reason ?? null } })),
    onSuccess: refresh,
    onError: notice.fail,
  });

  const addNote = useMutation({
    mutationFn: (kind: Schemas["CrmNoteKind"]) =>
      unwrap(api.POST("/api/v1/admin/crm/contacts/{id}/notes", { params: { path: { id: contactId! } }, body: { text: note.trim(), kind } })),
    onSuccess: async () => {
      setNote("");
      await refresh();
    },
    onError: notice.fail,
  });

  const c = detail.data?.contact;
  const set = (k: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [k]: e.target.value });

  if (!contactId) return null;

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center p-3 sm:p-6 animate-fade-in" role="dialog" aria-modal="true" aria-label={c?.name || "تفاصيل العميل"}>
      <button type="button" aria-label="إغلاق" onClick={onClose} className="absolute inset-0 cursor-pointer bg-[rgba(10,19,48,0.58)] backdrop-blur-sm" />
      <div className="relative flex max-h-[94vh] w-full max-w-[1120px] flex-col overflow-hidden rounded-[24px] border border-white/70 bg-[#F7F9FC] shadow-[0_30px_90px_-28px_rgba(4,12,35,0.55)] animate-modal-in" dir="rtl">
        <header className="flex items-center gap-3 border-b border-slate-200 bg-white px-4 py-3.5 sm:px-6">
          <div className="grid size-10 shrink-0 place-items-center rounded-xl bg-navy-900 text-white"><Users className="size-5" /></div>
          <div className="min-w-0 flex-1">
            <h2 className="truncate text-lg font-extrabold text-slate-950">{c?.name || "تفاصيل العميل"}</h2>
            <p className="text-xs text-slate-500">بيانات التواصل، المرحلة، وسجل المتابعة في مكان واحد</p>
          </div>
          <button type="button" onClick={onClose} className={btnOutline}>إغلاق</button>
        </header>
        <div className="min-h-0 flex-1 overflow-y-auto p-4 sm:p-6">
      {notice.node}
      <QueryState query={detail}>
        {(d) => (
          <>
            <div className={`${card} mb-4 flex flex-wrap items-center gap-2 rounded-2xl p-3.5`}>
              <a href={`tel:${d.contact.phone}`} className={`${btnSmall} border border-slate-200`}>
                <Phone className="size-3.5" />
                اتصال
              </a>
              <a href={whatsapp(d.contact.phone)} target="_blank" rel="noopener noreferrer" className={`${btnSmall} border border-slate-200`}>
                <MessageCircle className="size-3.5" />
                واتساب
              </a>
              <span className={`text-[12px] ${muted}`}>{SOURCE[d.contact.source] ?? d.contact.source} · اتضاف {fmtDate(d.contact.createdAtUtc)}</span>
              <TrashButton kind="crm" id={d.contact.id} name={d.contact.name} onDeleted={onClose} className="ms-auto !min-h-[32px] !px-2.5 !text-xs" />
            </div>

            <Section title="المرحلة الحالية">
              <div className="flex flex-wrap gap-1.5">
                {STAGES.map((st) => {
                  const on = d.contact.stage === st.key;
                  return (
                    <button
                      key={st.key}
                      type="button"
                      aria-pressed={on}
                      disabled={move.isPending || on}
                      onClick={() =>
                        st.key === "Lost"
                          ? setReason({
                              title: "مش مهتم",
                              body: "اكتب السبب عشان نفتكره لو رجعنا نكلمه.",
                              confirmLabel: "حفظ",
                              onConfirm: (text) => move.mutate({ stage: st.value, reason: text }),
                            })
                          : move.mutate({ stage: st.value })
                      }
                      className={`min-h-[36px] px-3 rounded-[10px] text-[13px] font-semibold border inline-flex items-center gap-1.5 transition-all ${
                        on ? "bg-navy-900 text-white border-navy-900" : "bg-white border-[#C9CFD9] hover:bg-slate-50 cursor-pointer"
                      }`}
                    >
                      <span className={`size-2 rounded-full ${st.dot}`} aria-hidden />
                      {st.label}
                    </button>
                  );
                })}
              </div>
              {d.contact.stage === "Lost" && d.contact.lostReason && <p className={`text-[12px] ${muted}`}>السبب: {d.contact.lostReason}</p>}
            </Section>

            <div className="grid gap-4 xl:grid-cols-[minmax(0,0.92fr)_minmax(0,1.08fr)]">
            <section className={`${card} rounded-2xl p-4 sm:p-5`}>
            <Section title="بيانات العميل">
              <form
                className="flex flex-col gap-2.5"
                onSubmit={(e) => {
                  e.preventDefault();
                  save.mutate();
                }}
              >
                <div className="grid grid-cols-2 gap-2">
                  <Field label="الاسم">
                    <TextInput value={form.name} onChange={set("name")} maxLength={120} />
                  </Field>
                  <Field label="الموبايل">
                    <TextInput value={form.phone} onChange={set("phone")} dir="ltr" inputMode="tel" />
                  </Field>
                  <Field label="الملعب">
                    <TextInput value={form.venueName} onChange={set("venueName")} maxLength={160} />
                  </Field>
                  <Field label="المنطقة الكبيرة">
                    <RegionInput id="crm-edit-regions" regions={regions} value={form.region} onChange={set("region")} />
                  </Field>
                  <Field label="الحي">
                    <TextInput value={form.area} onChange={set("area")} maxLength={120} />
                  </Field>
                </div>
                <Field label="نكلمه تاني يوم">
                  <TextInput type="date" value={form.followUp} onChange={set("followUp")} />
                </Field>
                <button type="submit" className={`${btnPrimary} self-start !min-h-[40px] !bg-navy-900 !shadow-none hover:!bg-navy-800`} disabled={save.isPending || !form.name.trim()}>
                  {save.isPending ? "جاري الحفظ…" : "حفظ"}
                </button>
              </form>
            </Section>
            </section>

            <section className={`${card} rounded-2xl p-4 sm:p-5`}>
            <Section title="الملاحظات والمكالمات">
              <div className="flex flex-col gap-2">
                <textarea
                  value={note}
                  onChange={(e) => setNote(e.target.value)}
                  maxLength={2000}
                  rows={3}
                  placeholder="اتقال إيه؟"
                  className="w-full rounded-xl border border-[#C9CFD9] px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-ink"
                />
                <div className="flex gap-2">
                  <button type="button" className={`${btnSmall} border border-slate-200`} disabled={!note.trim() || addNote.isPending} onClick={() => addNote.mutate(1)}>
                    <PhoneCall className="size-3.5" />
                    سجّل مكالمة
                  </button>
                  <button type="button" className={`${btnSmall} border border-slate-200`} disabled={!note.trim() || addNote.isPending} onClick={() => addNote.mutate(0)}>
                    <NotebookPen className="size-3.5" />
                    ملاحظة
                  </button>
                </div>
              </div>
              {d.notes.length === 0 ? (
                <p className={`text-[13px] ${muted}`}>لسه مفيش حاجة متسجلة.</p>
              ) : (
                <ol className="flex flex-col gap-2 mt-1">
                  {d.notes.map((n) => (
                    <li key={n.id} className={`rounded-xl px-3 py-2 text-[13px] ${n.kind === "StageChange" ? "bg-slate-50 text-slate-600" : "bg-white border border-[#E4E7EC]"}`}>
                      <div className="flex items-center justify-between gap-2 text-[11px] text-slate-500 mb-0.5">
                        <span className="font-semibold">
                          {NOTE_KIND[n.kind] ?? n.kind}
                          {n.authorName ? ` · ${n.authorName}` : ""}
                        </span>
                        <span>{fmtDateTime(n.createdAtUtc)}</span>
                      </div>
                      <p className="whitespace-pre-wrap leading-relaxed">{n.kind === "StageChange" ? stageText(n.text) : n.text}</p>
                    </li>
                  ))}
                </ol>
              )}
            </Section>
            </section>
            </div>
          </>
        )}
      </QueryState>
        </div>
      </div>
      <ReasonModal request={reason} onClose={() => setReason(null)} />
    </div>
  );
}

/** "New → Contacted: reason" from the API, in the board's words. */
function stageText(text: string) {
  return text.replace(/\b(New|Contacted|Interested|Onboarding|Active|Lost)\b/g, (k) => STAGE[k as StageKey]?.label ?? k);
}
