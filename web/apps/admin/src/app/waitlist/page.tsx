"use client";

import React, { useMemo, useState } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import { useConfirm } from "@malabak/ui";
import { KpiCard, Page, PageHeader, Pill, SearchBox, btnOutline, btnPrimary, btnSmall, muted, toArabicDigits } from "@/components/ui";
import { Pager, QueryState, Select, Table, fmtDateTime, useNotice, useListView } from "@/components/admin";
import { api, downloadFile, unwrap } from "@/lib/api";
import {
  AlertTriangle,
  Building2,
  Calendar,
  Check,
  CheckCircle2,
  ChevronDown,
  ChevronUp,
  Copy,
  Download,
  ExternalLink,
  LayoutGrid,
  Lock,
  MessageSquare,
  Phone,
  PhoneCall,
  Send,
  ShieldCheck,
  Sparkles,
  Table2,
  Trash2,
  Trophy,
  Users,
} from "lucide-react";

interface WaitlistEntry {
  id: string;
  audience: string | number;
  chosenPlan?: string | null;
  phone: string;
  consentRecordedAtUtc: string;
  createdAtUtc: string;
}

interface WaitlistPagedResponse {
  items: WaitlistEntry[];
  totalCount: number;
  page: number;
  pageSize: number;
}

const AUDIENCE_OPTIONS: [string, string][] = [
  ["", "كل المسجلين"],
  ["Player", "لاعبين (Player)"],
  ["Venue", "أصحاب ملاعب (Venue)"],
];

const PLAN_OPTIONS: [string, string][] = [
  ["", "كل الباقات"],
  ["Starter", "Starter — مجاني"],
  ["Growth", "Growth — ٤٩٩ ج.م"],
  ["Pro", "Pro — ٩٩٩ ج.م"],
];

const PAGE_SIZE = 24;

/**
 * Safely parses and formats Egyptian phone numbers from waitlist entries.
 * Avoids any raw "[ENCRYPTED]" or "0[ENCRYPTED]" leakage in UI.
 */
function formatWaitlistPhone(phone: string | null | undefined) {
  if (!phone || phone.includes("ENCRYPTED")) {
    return {
      isEncrypted: true,
      display: "سجل تجريبي سابق",
      formattedDisplay: "سجل تجريبي قديم (فُقد مفتاحه أثناء التطوير)",
      waUrl: null,
      telUrl: null,
      rawDigits: "",
    };
  }

  // Strip non-digits
  let digits = phone.replace(/\D/g, "");

  // Strip international prefix if already present (e.g. 2010... -> 10...)
  if (digits.startsWith("20") && digits.length >= 12) {
    digits = digits.slice(2);
  }
  // Strip leading 0 if present (e.g. 010... -> 10...)
  if (digits.startsWith("0")) {
    digits = digits.slice(1);
  }

  const localNumber = `0${digits}`;

  // Prettify Egyptian mobile numbers (01x xxxx xxxx)
  let formatted = localNumber;
  if (localNumber.length === 11) {
    formatted = `${localNumber.slice(0, 3)} ${localNumber.slice(3, 7)} ${localNumber.slice(7)}`;
  }

  return {
    isEncrypted: false,
    display: localNumber,
    formattedDisplay: formatted,
    waUrl: `https://wa.me/20${digits}`,
    telUrl: `tel:${localNumber}`,
    rawDigits: localNumber,
  };
}

export default function WaitlistPage() {
  const [audience, setAudience] = useState("");
  const [plan, setPlan] = useState("");
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [viewMode, setViewMode] = useListView();
  const [broadcastOpen, setBroadcastOpen] = useState(false);
  const [broadcastAudience, setBroadcastAudience] = useState<"all" | "Player" | "Venue">("all");
  const [broadcastMessage, setBroadcastMessage] = useState("");
  const [broadcastSummary, setBroadcastSummary] = useState<{ totalRecipients: number; sentCount: number; failedCount: number } | null>(null);
  const [copiedId, setCopiedId] = useState<string | null>(null);
  const [isExporting, setIsExporting] = useState(false);
  const notice = useNotice();
  const confirm = useConfirm();

  const waitlistQuery = useQuery({
    queryKey: ["admin-waitlist", audience, plan, page],
    queryFn: () =>
      unwrap(
        api.GET("/api/v1/admin/waitlist", {
          params: {
            query: {
              audience: audience || undefined,
              plan: plan || undefined,
              page,
              pageSize: PAGE_SIZE,
            },
          },
        }),
      ) as Promise<WaitlistPagedResponse>,
  });

  const handleCopyPhone = (phoneText: string, id: string) => {
    if (!phoneText) return;
    navigator.clipboard.writeText(phoneText);
    setCopiedId(id);
    setTimeout(() => setCopiedId(null), 2000);
  };

  const handleExportCsv = async () => {
    try {
      setIsExporting(true);
      const params = new URLSearchParams();
      params.set("export", "true");
      if (audience) params.set("audience", audience);
      if (plan) params.set("plan", plan);

      const filename = `malabak-waitlist-${new Date().toISOString().slice(0, 10)}.csv`;
      await downloadFile(`/api/v1/admin/waitlist?${params.toString()}`, filename);
      notice.ok("تم تصدير ملف المسجلين في قائمة الانتظار بنجاح.");
    } catch {
      notice.fail("تعذر تصدير ملف CSV، تأكد من صلاحيات الحساب وحاول ثانية.");
    } finally {
      setIsExporting(false);
    }
  };

  const handleDelete = async (id: string, entryLabel?: string) => {
    const ok = await confirm({
      title: "حذف من قائمة الانتظار",
      message: "هل أنت متأكد من حذف هذا السجل من قائمة الانتظار؟ لن يمكنك التراجع عن هذا الإجراء.",
      itemHighlight: entryLabel,
      confirmLabel: "نعم، احذف السجل",
      cancelLabel: "إلغاء",
      destructive: true,
      badge: "قائمة الانتظار",
    });
    if (!ok) return;

    try {
      await unwrap(
        api.DELETE("/api/v1/admin/waitlist/{id}", {
          params: { path: { id } },
        }),
      );
      notice.ok("تم حذف السجل بنجاح.");
      waitlistQuery.refetch();
    } catch {
      notice.fail("تعذر حذف السجل، يرجى المحاولة لاحقاً.");
    }
  };

  const handlePurgeCorrupted = async () => {
    const corrupted = rawItems.filter((i) => !i.phone || i.phone.includes("ENCRYPTED"));
    if (corrupted.length === 0) {
      notice.ok("لا توجد سجلات تجريبية تالفة في هذه الصفحة.");
      return;
    }
    const ok = await confirm({
      title: "تنظيف السجلات التجريبية التالفة",
      message: `هل أنت متأكد من حذف (${corrupted.length}) سجل تجريبي قديم غير قابل للقراءة؟ سيتم تنظيف هذه البيانات نهائياً لتطهير القائمة.`,
      confirmLabel: `حذف ${corrupted.length} سجل نهائياً`,
      cancelLabel: "تراجع",
      destructive: true,
      badge: "تنظيف وتطهير البيانات",
    });
    if (!ok) return;

    try {
      await Promise.all(
        corrupted.map((item) =>
          unwrap(
            api.DELETE("/api/v1/admin/waitlist/{id}", {
              params: { path: { id: item.id } },
            }),
          ),
        ),
      );
      notice.ok(`تم تنظيف وحذف ${corrupted.length} سجل تجريبي قديم بنجاح.`);
      waitlistQuery.refetch();
    } catch {
      notice.fail("تعذر إكمال حذف بعض السجلات.");
      waitlistQuery.refetch();
    }
  };

  const rawItems = waitlistQuery.data?.items ?? [];
  const corruptedCount = rawItems.filter((i) => !i.phone || i.phone.includes("ENCRYPTED")).length;
  const filteredItems = useMemo(() => {
    if (!search.trim()) return rawItems;
    const term = search.trim().toLowerCase();
    return rawItems.filter((item) => {
      const phoneParsed = formatWaitlistPhone(item.phone);
      const matchesPhone = phoneParsed.rawDigits.includes(term) || item.phone.toLowerCase().includes(term);
      const matchesId = item.id.toLowerCase().includes(term);
      const matchesPlan = item.chosenPlan ? item.chosenPlan.toLowerCase().includes(term) : false;
      return matchesPhone || matchesId || matchesPlan;
    });
  }, [rawItems, search]);

  const totalCount = waitlistQuery.data?.totalCount ?? 0;
  const totalPlayersInPage = rawItems.filter((i) => i.audience === "Player" || i.audience === 0 || String(i.audience).toLowerCase() === "player").length;
  const totalVenuesInPage = rawItems.filter((i) => i.audience === "Venue" || i.audience === 1 || String(i.audience).toLowerCase() === "venue").length;

  const broadcastMutation = useMutation({
    mutationFn: () =>
      unwrap(
        (api as any).POST("/api/v1/admin/waitlist/broadcast", {
          body: {
            message: broadcastMessage.trim(),
            audience: broadcastAudience === "all" ? null : broadcastAudience,
          },
        }),
      ) as Promise<{ totalRecipients: number; sentCount: number; failedCount: number }>,
    onSuccess: (res) => {
      setBroadcastSummary(res);
      notice.ok(`تم إرسال رسالة الواتساب بنجاح إلى ${toArabicDigits(res.sentCount)} من أصل ${toArabicDigits(res.totalRecipients)} مستلم.`);
    },
    onError: (e: any) => notice.fail(e?.message ?? "فشل إرسال الرسائل الجماعية"),
  });

  const handleSendBroadcast = async () => {
    const trimmed = broadcastMessage.trim();
    if (!trimmed) {
      notice.fail("اكتب نص الرسالة أولاً.");
      return;
    }
    const audienceLabel =
      broadcastAudience === "all" ? "كل المسجلين في القائمة" : broadcastAudience === "Player" ? "اللاعبين فقط" : "أصحاب الملاعب فقط";
    const ok = await confirm({
      title: "إرسال رسالة واتساب جماعية",
      message: `سيتم إرسال هذه الرسالة على واتساب إلى (${audienceLabel}). هل تريد المتابعة؟`,
      confirmLabel: "إرسال الآن",
      cancelLabel: "إلغاء",
    });
    if (!ok) return;
    setBroadcastSummary(null);
    broadcastMutation.mutate();
  };

  const isVenue = (row: WaitlistEntry) =>
    row.audience === "Venue" || row.audience === 1 || String(row.audience).toLowerCase() === "venue";

  return (
    <Page>
      <PageHeader
        title="قائمة الانتظار والمسجلين مبكراً (Launch Leads)"
        sub="المسجلون مبكراً من صفحة الهبوط لتطبيق اللاعبين وأصحاب الملاعب للتمييز والمكافآت وتفعيل العضوية المؤسسة."
        count={totalCount}
      >
        <div className="flex items-center gap-2">
          {corruptedCount > 0 && (
            <button
              type="button"
              onClick={handlePurgeCorrupted}
              className={`${btnOutline} gap-1.5 text-xs text-rose-700 border-rose-300 hover:bg-rose-50 shadow-2xs cursor-pointer`}
              title="حذف جميع السجلات التجريبية القديمة غير القابلة للقراءة في هذه الصفحة"
            >
              <Trash2 className="size-3.5 text-rose-600" />
              <span>تنظيف السجلات التجريبية ({toArabicDigits(corruptedCount)})</span>
            </button>
          )}
          <button
            type="button"
            onClick={handleExportCsv}
            disabled={isExporting || totalCount === 0}
            className={`${btnPrimary} gap-2 text-xs shadow-sm hover:shadow-md transition-all`}
          >
            <Download className="size-4" />
            {isExporting ? "جارٍ التصدير..." : "تصدير ملف CSV"}
          </button>
        </div>
      </PageHeader>

      {notice.node}

      {/* Metric Summary Cards */}
      <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
        <KpiCard
          label="إجمالي المسجلين في القائمة"
          value={toArabicDigits(totalCount)}
          hint="مهتمين بالتطبيق قبل الإطلاق (أعضاء مؤسسين)"
          icon={<Users className="size-4" aria-hidden />}
          tone="navy"
        />
        <KpiCard
          label="اللاعبين في الصفحة الحالية"
          value={toArabicDigits(totalPlayersInPage)}
          hint="مؤهلين لأول حجز من غير عمولة"
          icon={<Trophy className="size-4" aria-hidden />}
          tone="green"
        />
        <KpiCard
          label="أصحاب الملاعب في الصفحة الحالية"
          value={toArabicDigits(totalVenuesInPage)}
          hint="مؤهلين لفترة تجريبية مجانية أطول"
          icon={<Building2 className="size-4" aria-hidden />}
          tone="amber"
        />
      </div>

      {/* VIP / Launch Leads WhatsApp Broadcast Accordion */}
      <section className="bg-white rounded-2xl border border-emerald-200/90 shadow-xs overflow-hidden">
        <button
          type="button"
          onClick={() => setBroadcastOpen((v) => !v)}
          aria-expanded={broadcastOpen}
          className="w-full px-4 py-3 sm:px-5 sm:py-3.5 flex items-center justify-between gap-3 text-right hover:bg-emerald-50/40 transition-colors cursor-pointer"
        >
          <div className="flex items-center gap-2.5 min-w-0">
            <span className="size-8 rounded-xl bg-emerald-50 text-emerald-700 border border-emerald-200 flex items-center justify-center shrink-0">
              <MessageSquare className="size-4" />
            </span>
            <div className="min-w-0">
              <h2 className="text-sm font-extrabold text-slate-900">إرسال رسالة واتساب للأعضاء المميزين (VIP Broadcast)</h2>
              <span className={`text-xs ${muted} block truncate`}>اضغط هنا لكتابة رسالة وإرسالها على واتساب لجميع المسجلين في القائمة</span>
            </div>
          </div>
          <span className="size-8 rounded-xl border border-slate-200 bg-slate-50 text-slate-600 flex items-center justify-center shrink-0">
            {broadcastOpen ? <ChevronUp className="size-4" /> : <ChevronDown className="size-4" />}
          </span>
        </button>

        {broadcastOpen && (
          <div className="px-4 pb-4 sm:px-5 sm:pb-5 pt-3 border-t border-slate-100 flex flex-col gap-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <Select
                label="الفئة المستهدفة"
                value={broadcastAudience}
                onChange={(v) => setBroadcastAudience(v as "all" | "Player" | "Venue")}
                options={[
                  ["all", `الكل (${toArabicDigits(totalCount)})`],
                  ["Player", "اللاعبين فقط"],
                  ["Venue", "أصحاب الملاعب فقط"],
                ]}
              />
              <button
                type="button"
                onClick={() => setBroadcastMessage("")}
                className={btnSmall}
              >
                مسح
              </button>
            </div>

            <div className="grid lg:grid-cols-12 gap-4">
              <div className="lg:col-span-7 flex flex-col gap-2">
                <label className="text-xs font-bold text-slate-700">نص رسالة الواتساب</label>
                <textarea
                  rows={6}
                  maxLength={2000}
                  value={broadcastMessage}
                  onChange={(e) => setBroadcastMessage(e.target.value)}
                  placeholder="اكتب رسالتك هنا (يدعم الإيموجي والروابط والأسطر)..."
                  className="w-full rounded-xl border border-slate-200 bg-slate-50/50 p-3 text-sm leading-relaxed text-slate-900 focus:bg-white focus:outline-none focus:ring-2 focus:ring-emerald-500/30 focus:border-emerald-500"
                />
                <div className="flex items-center justify-between text-[11px] text-slate-500">
                  <span>يتم الإرسال بفاصل زمني آمن بين كل رسالة وأخرى</span>
                  <span>{toArabicDigits(broadcastMessage.length)} / ٢٠٠٠ حرف</span>
                </div>
              </div>

              <div className="lg:col-span-5 flex flex-col gap-2">
                <span className="text-xs font-bold text-slate-700">معاينة الرسالة على واتساب</span>
                <div className="flex-1 rounded-xl bg-[#ECE5DD] border border-slate-200 p-3.5 flex flex-col justify-between gap-3">
                  <div className="rounded-xl rounded-tr-xs bg-[#DCF8C6] text-slate-900 p-3 text-xs leading-relaxed whitespace-pre-wrap shadow-2xs border border-emerald-200/70">
                    {broadcastMessage.trim() || "ستظهر معاينة الرسالة هنا..."}
                  </div>

                  <div className="flex flex-wrap items-center justify-between gap-2 pt-2">
                    {broadcastSummary ? (
                      <span className="text-xs font-bold text-emerald-900 bg-white/90 px-2.5 py-1 rounded-lg border border-emerald-200">
                        تم الإرسال: {toArabicDigits(broadcastSummary.sentCount)} / {toArabicDigits(broadcastSummary.totalRecipients)}
                        {broadcastSummary.failedCount > 0 ? ` (فشل: ${toArabicDigits(broadcastSummary.failedCount)})` : ""}
                      </span>
                    ) : (
                      <span className="text-[11px] text-slate-600">جاهز للإرسال عبر CodeFiye WhatsApp</span>
                    )}

                    <button
                      type="button"
                      disabled={broadcastMutation.isPending || !broadcastMessage.trim() || totalCount === 0}
                      onClick={handleSendBroadcast}
                      className={`${btnPrimary} bg-emerald-600 hover:bg-emerald-700 gap-2 text-xs`}
                    >
                      <Send className="size-3.5" />
                      {broadcastMutation.isPending ? "جاري الإرسال للجميع…" : "إرسال الرسالة للجميع"}
                    </button>
                  </div>
                </div>
              </div>
            </div>
          </div>
        )}
      </section>

      {/* Search & Filter Toolbar */}
      <div className="bg-white p-3 sm:p-3.5 rounded-2xl border border-slate-200/90 shadow-xs flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-2.5 flex-1 min-w-[280px]">
          <div className="w-full sm:w-72 lg:w-80 shrink-0">
            <SearchBox
              value={search}
              onChange={(v) => {
                setSearch(v);
                setPage(1);
              }}
              placeholder="ابحث برقم الموبايل، الكود أو الباقة..."
            />
          </div>

          <div className="w-40 sm:w-44 shrink-0">
            <select
              aria-label="الجمهور"
              value={audience}
              onChange={(e) => {
                setAudience(e.target.value);
                setPage(1);
              }}
              className="w-full min-h-[44px] px-3 rounded-xl border border-[#C9CFD9] bg-white text-xs font-semibold text-slate-800 hover:border-slate-400 focus:outline-none focus:ring-2 focus:ring-ink focus:border-ink transition-all cursor-pointer"
            >
              {AUDIENCE_OPTIONS.map(([v, t]) => (
                <option key={v} value={v}>
                  {t}
                </option>
              ))}
            </select>
          </div>

          <div className="w-40 sm:w-44 shrink-0">
            <select
              aria-label="الباقة المختارة"
              value={plan}
              onChange={(e) => {
                setPlan(e.target.value);
                setPage(1);
              }}
              className="w-full min-h-[44px] px-3 rounded-xl border border-[#C9CFD9] bg-white text-xs font-semibold text-slate-800 hover:border-slate-400 focus:outline-none focus:ring-2 focus:ring-ink focus:border-ink transition-all cursor-pointer"
            >
              {PLAN_OPTIONS.map(([v, t]) => (
                <option key={v} value={v}>
                  {t}
                </option>
              ))}
            </select>
          </div>

          {(audience || plan || search) && (
            <button
              type="button"
              onClick={() => {
                setAudience("");
                setPlan("");
                setSearch("");
                setPage(1);
              }}
              className="min-h-[44px] px-3 rounded-xl text-xs font-bold text-slate-500 hover:text-slate-800 hover:bg-slate-100 transition-colors cursor-pointer"
            >
              إعادة ضبط
            </button>
          )}
        </div>

        {/* View Switcher: Cards vs Table */}
        <div className="inline-flex rounded-xl bg-slate-100 p-1 border border-slate-200 shrink-0">
          <button
            type="button"
            className={`inline-flex items-center gap-1.5 px-3.5 py-1.5 rounded-lg text-xs font-bold transition-all cursor-pointer ${
              viewMode === "cards" ? "bg-white text-slate-900 shadow-xs" : "text-[#5B6475] hover:text-slate-900"
            }`}
            onClick={() => setViewMode("cards")}
          >
            <LayoutGrid className="size-3.5" />
            <span>بطاقات</span>
          </button>
          <button
            type="button"
            className={`inline-flex items-center gap-1.5 px-3.5 py-1.5 rounded-lg text-xs font-bold transition-all cursor-pointer ${
              viewMode === "table" ? "bg-white text-slate-900 shadow-xs" : "text-[#5B6475] hover:text-slate-900"
            }`}
            onClick={() => setViewMode("table")}
          >
            <Table2 className="size-3.5" />
            <span>جدول</span>
          </button>
        </div>
      </div>

      {/* Main Query State & Data Display */}
      <QueryState
        query={waitlistQuery}
        isEmpty={(d) => d.items.length === 0}
        emptyTitle="قائمة الانتظار فارغة حالياً"
        emptyDescription={
          audience || plan
            ? "لا يوجد مسجلون يطابقون الفلاتر المحددة حالياً. يمكنك تغيير أو إعادة ضبط الفلتر."
            : "لم يسجل أي زائر في قائمة انتظار صفحة الهبوط حتى الآن."
        }
        emptyIcon="users"
        emptyAction={
          audience || plan
            ? {
                label: "إعادة ضبط الفلاتر",
                onClick: () => {
                  setAudience("");
                  setPlan("");
                  setPage(1);
                },
              }
            : undefined
        }
      >
        {() => (
          <>
            {filteredItems.length === 0 ? (
              <div className="bg-white p-12 rounded-2xl border border-slate-200 text-center flex flex-col items-center justify-center gap-2">
                <b className="text-base text-slate-800">لا توجد نتائج مطابقة للبحث</b>
                <span className={`text-xs ${muted}`}>لا يوجد مسجل برقم الموبايل أو المعايير التي أدخلتها.</span>
              </div>
            ) : viewMode === "cards" ? (
              <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-5 sm:gap-6">
                {filteredItems.map((item) => {
                  const isV = isVenue(item);
                  const phoneInfo = formatWaitlistPhone(item.phone);
                  const isCopied = copiedId === item.id;

                  return (
                    <div
                      key={item.id}
                      className="bg-white rounded-2xl p-5 flex flex-col justify-between gap-4 border border-slate-200 shadow-xs hover:shadow-md hover:border-slate-300 transition-all relative overflow-hidden group"
                    >
                      {/* Top Header Row */}
                      <div className="flex items-center justify-between gap-3">
                        <div className="flex items-center gap-3">
                          <div
                            className={`w-11 h-11 rounded-xl flex items-center justify-center shrink-0 ${
                              isV
                                ? "bg-amber-100/90 text-amber-800 border border-amber-200/80 shadow-xs"
                                : "bg-emerald-100/90 text-emerald-800 border border-emerald-200/80 shadow-xs"
                            }`}
                          >
                            {isV ? <Building2 className="w-5 h-5 text-amber-800" /> : <Users className="w-5 h-5 text-emerald-800" />}
                          </div>
                          <div className="flex flex-col">
                            <div className="flex items-center gap-2">
                              <span className="font-bold text-sm text-slate-900">
                                {isV ? "صاحب منشأة / ملعب" : "لاعب كرة قدم"}
                              </span>
                              <span
                                className={`text-[10px] font-bold px-2 py-0.5 rounded-full ${
                                  isV
                                    ? "bg-amber-100/80 text-amber-900 border border-amber-200/60"
                                    : "bg-emerald-100/80 text-emerald-900 border border-emerald-200/60"
                                }`}
                              >
                                {isV ? "Venue" : "Player"}
                              </span>
                            </div>
                            <span className="text-[11px] text-slate-500 font-medium">
                              {isV ? "مهتم بإدارة الحجوزات ونمو النادي" : "مهتم بحجز الملاعب وتكوين المباريات"}
                            </span>
                          </div>
                        </div>

                        <span className="inline-flex items-center gap-1 text-[11px] font-bold px-2.5 py-1 rounded-xl bg-gradient-to-r from-amber-50 to-amber-100/60 text-amber-800 border border-amber-300/60 shadow-2xs shrink-0">
                          <Sparkles className="w-3.5 h-3.5 text-amber-600" />
                          مؤسس VIP
                        </span>
                      </div>

                      {/* Phone Box Container */}
                      <div className="bg-slate-50/80 border border-slate-200/80 rounded-xl p-3 flex items-center justify-between gap-3">
                        {phoneInfo.isEncrypted ? (
                          <div className="flex items-center gap-2.5">
                            <div className="w-9 h-9 rounded-lg bg-amber-50 text-amber-600 border border-amber-200/60 flex items-center justify-center shrink-0">
                              <AlertTriangle className="w-4 h-4 text-amber-600" />
                            </div>
                            <div className="flex flex-col">
                              <span className="text-xs font-bold text-amber-900">سجل تجريبي سابق</span>
                              <span className="text-[10px] text-slate-500">فُقد مفتاح اختباره أثناء مرحلة التطوير</span>
                            </div>
                          </div>
                        ) : (
                          <div className="flex items-center gap-2.5">
                            <div className="w-9 h-9 rounded-lg bg-emerald-100/80 text-emerald-800 border border-emerald-200/60 flex items-center justify-center shrink-0">
                              <Phone className="w-4 h-4 text-emerald-700" />
                            </div>
                            <div className="flex flex-col">
                              <span className="text-base font-extrabold font-mono tracking-wider text-slate-900" dir="ltr">
                                {phoneInfo.formattedDisplay}
                              </span>
                              <span className="text-[10px] text-slate-500 font-medium">رقم الموبايل المسجل</span>
                            </div>
                          </div>
                        )}

                        {/* Action Buttons */}
                        <div className="flex items-center gap-1.5 shrink-0">
                          {phoneInfo.isEncrypted ? (
                            <button
                              type="button"
                              onClick={() => handleDelete(item.id, "سجل تجريبي قديم")}
                              title="حذف هذا السجل التجريبي القديم"
                              className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-semibold bg-rose-50 hover:bg-rose-100 text-rose-700 border border-rose-200 transition-colors cursor-pointer"
                            >
                              <Trash2 className="w-3.5 h-3.5 text-rose-600" />
                              <span>حذف</span>
                            </button>
                          ) : (
                            <>
                              <button
                                type="button"
                                onClick={() => handleCopyPhone(phoneInfo.rawDigits, item.id)}
                                title="نسخ الرقم"
                                className="inline-flex items-center gap-1 px-2.5 py-1.5 rounded-lg text-xs font-semibold bg-white hover:bg-slate-100 border border-slate-200 text-slate-700 shadow-2xs transition-colors cursor-pointer"
                              >
                                {isCopied ? <Check className="w-3.5 h-3.5 text-emerald-600" /> : <Copy className="w-3.5 h-3.5" />}
                                <span>{isCopied ? "تم" : "نسخ"}</span>
                              </button>

                              {phoneInfo.waUrl && (
                                <a
                                  href={phoneInfo.waUrl}
                                  target="_blank"
                                  rel="noopener noreferrer"
                                  title="محادثة واتساب مباشرة"
                                  className="inline-flex items-center gap-1 px-3 py-1.5 rounded-lg text-xs font-bold bg-[#25D366] hover:bg-[#20ba5a] text-white shadow-xs transition-colors"
                                >
                                  <MessageSquare className="w-3.5 h-3.5 fill-white text-white" />
                                  <span>واتساب</span>
                                </a>
                              )}

                              {phoneInfo.telUrl && (
                                <a
                                  href={phoneInfo.telUrl}
                                  title="اتصال هاتفي مباشر"
                                  className="p-1.5 rounded-lg text-slate-600 hover:text-slate-900 hover:bg-slate-100 border border-slate-200 bg-white transition-colors"
                                >
                                  <PhoneCall className="w-3.5 h-3.5" />
                                </a>
                              )}

                              <button
                                type="button"
                                onClick={() => handleDelete(item.id, `المسجل: ${phoneInfo.formattedDisplay}`)}
                                title="حذف السجل"
                                className="p-1.5 rounded-lg text-slate-400 hover:text-rose-600 hover:bg-rose-50 border border-transparent hover:border-rose-200 transition-colors cursor-pointer"
                              >
                                <Trash2 className="w-3.5 h-3.5" />
                              </button>
                            </>
                          )}
                        </div>
                      </div>

                      {/* Chosen Plan (Venue) */}
                      {isV && (
                        <div className="flex items-center justify-between text-xs px-1">
                          <span className="text-slate-500 font-medium">الباقة المفضلة:</span>
                          {item.chosenPlan ? (
                            <span
                              className={`font-bold px-2.5 py-0.5 rounded-md text-xs border ${
                                item.chosenPlan === "Pro"
                                  ? "bg-purple-50 text-purple-800 border-purple-200"
                                  : item.chosenPlan === "Growth"
                                  ? "bg-blue-50 text-blue-800 border-blue-200"
                                  : "bg-slate-100 text-slate-800 border-slate-200"
                              }`}
                            >
                              {item.chosenPlan === "Pro"
                                ? "Pro (الاحترافية — ٩٩٩ ج.م)"
                                : item.chosenPlan === "Growth"
                                ? "Growth (النمو — ٤٩٩ ج.م)"
                                : `${item.chosenPlan} (مجانية)`}
                            </span>
                          ) : (
                            <span className="text-slate-400">لم تحدد باقة بعد</span>
                          )}
                        </div>
                      )}

                      {/* Card Footer */}
                      <div className="flex items-center justify-between text-[11px] text-slate-500 pt-3 border-t border-slate-100">
                        <div className="flex items-center gap-1.5 text-emerald-700 font-semibold">
                          <ShieldCheck className="size-3.5 text-emerald-600 shrink-0" />
                          <span>موافقة موثقة (قانون ١٥١/٢٠٢٠)</span>
                        </div>
                        <div className="flex items-center gap-1 text-slate-500 font-medium">
                          <Calendar className="size-3 text-slate-400 shrink-0" />
                          <span>{fmtDateTime(item.createdAtUtc)}</span>
                        </div>
                      </div>
                    </div>
                  );
                })}
              </div>
            ) : (
              <Table
                caption="قائمة الانتظار"
                rows={filteredItems}
                rowKey={(r) => r.id}
                columns={[
                  {
                    title: "رقم الموبايل",
                    cell: (r) => {
                      const phoneInfo = formatWaitlistPhone(r.phone);
                      const isCopied = copiedId === r.id;

                      if (phoneInfo.isEncrypted) {
                        return (
                          <div className="flex items-center gap-1.5 text-amber-800 text-xs font-medium">
                            <AlertTriangle className="size-3.5 text-amber-600 shrink-0" />
                            <span>{phoneInfo.formattedDisplay}</span>
                          </div>
                        );
                      }

                      return (
                        <div className="flex items-center gap-2">
                          <span className="font-mono font-bold text-slate-900 text-sm" dir="ltr">
                            {phoneInfo.formattedDisplay}
                          </span>
                          <button
                            type="button"
                            onClick={() => handleCopyPhone(phoneInfo.rawDigits, r.id)}
                            className="text-slate-400 hover:text-slate-700 p-1 cursor-pointer transition-colors"
                            title="نسخ الرقم"
                          >
                            {isCopied ? <Check className="size-3.5 text-emerald-600" /> : <Copy className="size-3.5" />}
                          </button>
                        </div>
                      );
                    },
                  },
                  {
                    title: "الفئة",
                    cell: (r) => {
                      const isV = isVenue(r);
                      return (
                        <span
                          className={`inline-flex items-center gap-1 px-2.5 py-0.5 rounded-md text-xs font-bold ${
                            isV ? "bg-amber-100 text-amber-900 border border-amber-200/60" : "bg-emerald-100 text-emerald-900 border border-emerald-200/60"
                          }`}
                        >
                          {isV ? <Building2 className="size-3 text-amber-700" /> : <Users className="size-3 text-emerald-700" />}
                          {isV ? "صاحب ملعب" : "لاعب"}
                        </span>
                      );
                    },
                  },
                  {
                    title: "الباقة المختارة",
                    cell: (r) =>
                      r.chosenPlan ? (
                        <span className="font-bold text-slate-800 text-xs bg-slate-100 px-2 py-0.5 rounded border border-slate-200">
                          {r.chosenPlan}
                        </span>
                      ) : (
                        <span className={muted}>—</span>
                      ),
                  },
                  {
                    title: "الموافقة القانونية",
                    cell: () => (
                      <span className="inline-flex items-center gap-1 text-xs text-emerald-700 font-semibold">
                        <CheckCircle2 className="size-3.5 text-emerald-600" />
                        مسجلة (قانون ١٥١)
                      </span>
                    ),
                  },
                  {
                    title: "تاريخ التسجيل",
                    cell: (r) => <span className="text-xs text-slate-600 font-medium">{fmtDateTime(r.createdAtUtc)}</span>,
                  },
                  {
                    title: "إجراء سريع",
                    cell: (r) => {
                      const phoneInfo = formatWaitlistPhone(r.phone);
                      if (phoneInfo.isEncrypted) {
                        return (
                          <button
                            type="button"
                            onClick={() => handleDelete(r.id, "سجل تجريبي قديم")}
                            className="inline-flex items-center gap-1 text-xs text-rose-700 hover:text-rose-900 bg-rose-50 hover:bg-rose-100 px-2 py-1 rounded border border-rose-200 transition-colors cursor-pointer"
                            title="حذف هذا السجل التجريبي القديم"
                          >
                            <Trash2 className="size-3 text-rose-600" />
                            <span>حذف</span>
                          </button>
                        );
                      }

                      return (
                        <div className="flex items-center gap-2">
                          <a
                            href={phoneInfo.waUrl ?? "#"}
                            target="_blank"
                            rel="noopener noreferrer"
                            className="inline-flex items-center gap-1 text-xs font-bold text-emerald-700 hover:text-emerald-800 bg-emerald-50 hover:bg-emerald-100 px-2.5 py-1 rounded-lg border border-emerald-200 transition-colors"
                          >
                            <MessageSquare className="size-3" />
                            <span>واتساب</span>
                          </a>

                          {phoneInfo.telUrl && (
                            <a
                              href={phoneInfo.telUrl}
                              className="text-slate-500 hover:text-slate-800 p-1"
                              title="اتصال هاتفي"
                            >
                              <PhoneCall className="size-3.5" />
                            </a>
                          )}

                          <button
                            type="button"
                            onClick={() => handleDelete(r.id, `المسجل: ${phoneInfo.formattedDisplay}`)}
                            className="text-slate-400 hover:text-rose-600 p-1 cursor-pointer transition-colors"
                            title="حذف السجل"
                          >
                            <Trash2 className="size-3.5" />
                          </button>
                        </div>
                      );
                    },
                  },
                ]}
              />
            )}

            <Pager
              page={page}
              pageSize={PAGE_SIZE}
              total={totalCount}
              onChange={(p) => setPage(p)}
            />
          </>
        )}
      </QueryState>
    </Page>
  );
}
