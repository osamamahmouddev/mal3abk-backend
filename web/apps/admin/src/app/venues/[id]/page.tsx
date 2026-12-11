"use client";

import React, { useMemo, useState } from "react";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import type { Schemas } from "@malabak/api-client";
import {
  KpiCard,
  KV,
  Page,
  Pill,
  ReasonModal,
  type ReasonRequest,
  SearchBox,
  Segmented,
  btnDanger,
  btnOutline,
  btnPrimary,
  btnSmall,
  card,
  money,
  muted,
} from "@/components/ui";
import { QueryState, Section, Select, Table, fmtDate, fmtDateTime, num, useNotice } from "@/components/admin";
import { usePlaceNames } from "@/lib/place-names";
import { api, unwrap } from "@/lib/api";
import { useStepUp } from "@/lib/stepup";
import {
  ArrowRight,
  Award,
  BadgePercent,
  Banknote,
  Building2,
  CalendarCheck,
  CalendarDays,
  Check,
  Crown,
  LayoutGrid,
  MapPin,
  MessageSquareWarning,
  Phone,
  Smartphone,
  Users,
  Wallet,
  X,
} from "lucide-react";

type BookingRow = Schemas["AdminBookingListItem"];

const APPROVAL_MAP: Record<string, string> = {
  PendingApproval: "قيد المراجعة",
  Approved: "معتمد",
  Rejected: "مرفوض",
  NeedsMoreInfo: "ناقص بيانات",
  Suspended: "موقوف",
};

const APPROVAL_TONE: Record<string, "ok" | "warn" | "bad" | "neutral"> = {
  Approved: "ok",
  PendingApproval: "warn",
  NeedsMoreInfo: "warn",
  Rejected: "bad",
  Suspended: "bad",
};

const BOOKING_STATUS_OPTIONS: [string, string][] = [
  ["", "كل الحالات"],
  ["PendingDeposit", "مستني العربون"],
  ["ProofSubmitted", "إيصال مرفوع"],
  ["UnderReview", "تحت المراجعة"],
  ["Confirmed", "مؤكد"],
  ["Completed", "مكتمل"],
  ["Cancelled", "ملغي"],
  ["Rejected", "مرفوض"],
  ["Expired", "منتهي"],
  ["NoShow", "غياب"],
];

const BOOKING_STATUS_MAP = Object.fromEntries(BOOKING_STATUS_OPTIONS);

const BOOKING_TONE: Record<string, "ok" | "warn" | "bad" | "neutral"> = {
  Confirmed: "ok",
  Completed: "ok",
  PendingDeposit: "warn",
  ProofSubmitted: "warn",
  UnderReview: "warn",
  Cancelled: "bad",
  Rejected: "bad",
  Expired: "neutral",
  NoShow: "bad",
};

const TURF_LABELS: Record<string, string> = {
  ArtificialTurf: "نجيل صناعي",
  NaturalGrass: "نجيل طبيعي",
  Hybrid: "نجيل هجين",
  Tartan: "ترتان / مطاطي",
  HardCourt: "أسمنتي / صلب",
  Parquet: "باركيه صالات",
  Sand: "رملي / شاطئي",
};

const COMMISSION_TYPE_MAP: Record<string, string> = {
  PlatformDefault: "عمولة المنصة الافتراضية",
  PerHourFixed: "مبلغ ثابت لكل ساعة",
  Percentage: "نسبة مئوية",
  Exempt: "معفي من العمولة",
};

const TABS: [string, string][] = [
  ["bookings", "كل الحجوزات"],
  ["customers", "عملاء النادي"],
  ["pitches", "الملاعب الفرعية"],
  ["finance", "التحويلات والشكاوى"],
];

interface CustomerSummary {
  key: string;
  name: string;
  phone: string;
  totalBookings: number;
  confirmedBookings: number;
  cancelledBookings: number;
  totalSpent: number;
  lastBookingUtc: string;
}

export default function VenueDetailPage() {
  const params = useParams<{ id: string }>();
  const venueId = params?.id;
  const queryClient = useQueryClient();
  const stepUp = useStepUp();
  const notice = useNotice();
  const place = usePlaceNames();

  const [tab, setTab] = useState("bookings");
  const [bookingSearch, setBookingSearch] = useState("");
  const [bookingStatus, setBookingStatus] = useState("");
  const [reason, setReason] = useState<ReasonRequest | null>(null);

  const detail = useQuery({
    queryKey: ["admin-venue", venueId],
    enabled: !!venueId,
    queryFn: () => unwrap(api.GET("/api/v1/admin/venues/{venueId}", { params: { path: { venueId: venueId! } } })),
  });

  const statement = useQuery({
    queryKey: ["admin-payout-statement", venueId],
    enabled: !!venueId,
    queryFn: () => unwrap(api.GET("/api/v1/admin/payouts/venues/{venueId}", { params: { path: { venueId: venueId! } } })),
  });

  const bookingsQuery = useQuery({
    queryKey: ["admin-venue-all-bookings", venueId],
    enabled: !!venueId,
    queryFn: () =>
      unwrap(
        api.GET("/api/v1/admin/bookings", {
          params: { query: { venueId: venueId!, page: 1, pageSize: 100 } },
        }),
      ),
  });

  const complaints = useQuery({
    queryKey: ["admin-venue-complaints", venueId],
    enabled: !!venueId,
    queryFn: () => unwrap(api.GET("/api/v1/admin/venues/{venueId}/complaints", { params: { path: { venueId: venueId! } } })),
  });

  const togglePublish = useMutation({
    mutationFn: (isPublished: boolean) =>
      unwrap(
        (api as any).POST("/api/v1/admin/venues/{venueId}/publish", {
          params: { path: { venueId: venueId! } },
          body: { isPublished },
        }),
      ),
    onSuccess: async (_, isPublished) => {
      notice.ok(isPublished ? "تم نشر الملعب بنجاح وهيظهر في التطبيق الآن." : "تم إلغاء نشر الملعب وتحويله لمسودة.");
      await queryClient.invalidateQueries({ queryKey: ["admin-venue", venueId] });
      await queryClient.invalidateQueries({ queryKey: ["admin-venues"] });
    },
    onError: notice.fail,
  });

  type ActionKind = "suspend" | "reactivate" | "ask" | "note";
  const action = useMutation({
    mutationFn: ({ kind, text }: { kind: ActionKind; text: string }) => {
      const path = { venueId: venueId! };
      switch (kind) {
        case "suspend":
          return stepUp((headers) => unwrap(api.POST("/api/v1/admin/venues/{venueId}/suspend", { params: { path }, headers, body: { reason: text } })));
        case "reactivate":
          return unwrap(api.POST("/api/v1/admin/venues/{venueId}/reactivate", { params: { path }, body: { reason: text } }));
        case "ask":
          return unwrap(api.POST("/api/v1/admin/venues/{venueId}/ask-owner", { params: { path }, body: { reason: text } }));
        case "note":
          return unwrap(api.PUT("/api/v1/admin/venues/{venueId}/admin-note", { params: { path }, body: { note: text } }));
      }
    },
    onSuccess: async (_, { kind }) => {
      notice.ok({ suspend: "تم إيقاف الملعب.", reactivate: "تم إعادة تفعيل الملعب.", ask: "تم إرسال الطلب للمالك.", note: "تم حفظ الملاحظة الإدارية." }[kind]);
      await queryClient.invalidateQueries({ queryKey: ["admin-venue", venueId] });
      await queryClient.invalidateQueries({ queryKey: ["admin-venues"] });
    },
    onError: notice.fail,
  });

  const allBookings = bookingsQuery.data?.items ?? [];
  const totalBookingsCount = bookingsQuery.data?.total ?? allBookings.length;

  const { customers, topCustomer, pitchStats, bookingTotals } = useMemo(() => {
    const custMap = new Map<string, CustomerSummary>();
    const pMap = new Map<string, { total: number; confirmed: number; revenue: number; deposits: number }>();
    let confirmed = 0;
    let totalValue = 0;

    for (const b of allBookings) {
      const isConfirmed = b.status === "Confirmed" || b.status === "Completed";
      const isCancelled = b.status === "Cancelled" || b.status === "Rejected" || b.status === "Expired";
      if (isConfirmed) {
        confirmed++;
        totalValue += b.totalPrice ?? 0;
      }

      // Per-pitch aggregation
      const ps = pMap.get(b.pitchId) ?? { total: 0, confirmed: 0, revenue: 0, deposits: 0 };
      ps.total += 1;
      if (isConfirmed) {
        ps.confirmed += 1;
        ps.revenue += b.totalPrice ?? 0;
        ps.deposits += b.depositAmount ?? 0;
      }
      pMap.set(b.pitchId, ps);

      // Per-customer aggregation
      const custKey = b.playerId || b.customerPhone || b.customerName || "unknown";
      const existing = custMap.get(custKey) ?? {
        key: custKey,
        name: b.customerName?.trim() || "لاعب مسجل",
        phone: b.customerPhone?.trim() || "—",
        totalBookings: 0,
        confirmedBookings: 0,
        cancelledBookings: 0,
        totalSpent: 0,
        lastBookingUtc: b.createdAtUtc,
      };
      existing.totalBookings += 1;
      if (isConfirmed) {
        existing.confirmedBookings += 1;
        existing.totalSpent += b.totalPrice ?? 0;
      }
      if (isCancelled) {
        existing.cancelledBookings += 1;
      }
      if (b.createdAtUtc > existing.lastBookingUtc) {
        existing.lastBookingUtc = b.createdAtUtc;
      }
      if (existing.name === "لاعب مسجل" && b.customerName?.trim()) {
        existing.name = b.customerName.trim();
      }
      if (existing.phone === "—" && b.customerPhone?.trim()) {
        existing.phone = b.customerPhone.trim();
      }
      custMap.set(custKey, existing);
    }

    const sortedCustomers = Array.from(custMap.values()).sort(
      (a, b) => b.totalBookings - a.totalBookings || b.confirmedBookings - a.confirmedBookings || b.totalSpent - a.totalSpent,
    );

    return {
      customers: sortedCustomers,
      topCustomer: sortedCustomers[0] ?? null,
      pitchStats: pMap,
      bookingTotals: { confirmed, totalValue },
    };
  }, [allBookings]);

  const filteredBookings = useMemo(() => {
    const q = bookingSearch.trim().toLowerCase();
    return allBookings.filter((b) => {
      if (bookingStatus && b.status !== bookingStatus) return false;
      if (!q) return true;
      return (
        b.reference.toLowerCase().includes(q) ||
        (b.customerName ?? "").toLowerCase().includes(q) ||
        (b.customerPhone ?? "").toLowerCase().includes(q) ||
        (b.pitchName ?? "").toLowerCase().includes(q)
      );
    });
  }, [allBookings, bookingSearch, bookingStatus]);

  return (
    <Page>
      {notice.node}

      <QueryState query={detail}>
        {(v) => {
          const bal = statement.data?.balance;
          const activePitches = v.pitches.filter((p) => p.isActive).length;

          return (
            <>
              {/* Top ERP-style Header */}
              <header className="flex flex-wrap items-start justify-between gap-4 pb-2 border-b border-slate-200/80">
                <div className="flex items-start gap-3">
                  <div className="size-12 rounded-2xl bg-[#0F1B3D] text-white flex items-center justify-center shrink-0 shadow-sm">
                    <Building2 className="size-6" />
                  </div>
                  <div className="flex flex-col gap-1">
                    <div className="flex flex-wrap items-center gap-2">
                      <h1 className="text-xl sm:text-2xl font-extrabold text-slate-900">{v.name}</h1>
                      <Pill tone={APPROVAL_TONE[v.approvalStatus] ?? "neutral"}>
                        {APPROVAL_MAP[v.approvalStatus] ?? v.approvalStatus}
                      </Pill>
                      <Pill tone={v.isPublished ? "ok" : "neutral"}>
                        {v.isPublished ? "منشور" : "مسودة"}
                      </Pill>
                    </div>
                    <div className="flex flex-wrap items-center gap-3 text-xs text-slate-500">
                      <span className="inline-flex items-center gap-1">
                        <MapPin className="size-3.5" />
                        {place.city(v.city)}، {place.area(v.area, v.city)} — {v.address}
                      </span>
                      <span dir="ltr" className="font-mono text-[11px] bg-slate-100 px-2 py-0.5 rounded text-slate-600">
                        {v.id.slice(0, 8)}
                      </span>
                    </div>
                  </div>
                </div>

                <div className="flex flex-wrap items-center gap-2">
                  <Link href="/venues" className={btnOutline}>
                    <ArrowRight className="size-4" />
                    رجوع إلى الملاعب
                  </Link>
                  {v.approvalStatus === "Approved" && (
                    <button
                      type="button"
                      disabled={togglePublish.isPending}
                      onClick={() => togglePublish.mutate(!v.isPublished)}
                      className={v.isPublished ? btnSmall : btnPrimary}
                    >
                      {v.isPublished ? "إلغاء النشر" : "نشر الملعب"}
                    </button>
                  )}
                  <button
                    type="button"
                    className={btnSmall}
                    onClick={() =>
                      setReason({
                        title: "حفظ ملاحظة إدارية",
                        body: "الملاحظة تظهر للإدارة فقط لمتابعة حالة النادي.",
                        confirmLabel: "حفظ الملاحظة",
                        onConfirm: (text) => action.mutate({ kind: "note", text }),
                      })
                    }
                  >
                    ملاحظة إدارية
                  </button>
                  {v.approvalStatus === "Suspended" ? (
                    <button
                      type="button"
                      className={btnPrimary}
                      onClick={() =>
                        setReason({
                          title: "إعادة تفعيل النادي",
                          body: "سيتم إعادة تفعيل النادي ليتمكن من استقبال الحجوزات.",
                          confirmLabel: "تأكيد التفعيل",
                          onConfirm: (text) => action.mutate({ kind: "reactivate", text }),
                        })
                      }
                    >
                      إعادة تفعيل
                    </button>
                  ) : (
                    <button
                      type="button"
                      className={btnDanger}
                      onClick={() =>
                        setReason({
                          title: "إيقاف الملعب",
                          body: "سيتم إيقاف النادي مؤقتًا وإخطار المالك بالسبب.",
                          confirmLabel: "إيقاف",
                          onConfirm: (text) => action.mutate({ kind: "suspend", text }),
                        })
                      }
                    >
                      إيقاف الملعب
                    </button>
                  )}
                </div>
              </header>

              {/* Top KPI Cards Row (like image 2) */}
              <div className="grid grid-cols-2 lg:grid-cols-5 gap-3">
                <KpiCard
                  label="إجمالي الحجوزات"
                  value={num(totalBookingsCount)}
                  hint={`منها ${num(bookingTotals.confirmed)} مؤكد ومكتمل`}
                  icon={<CalendarDays className="size-4" />}
                  tone="navy"
                />
                <KpiCard
                  label="إجمالي العرابين المحصلة"
                  value={bal ? money(bal.depositsReceived) : "…"}
                  hint={bal ? `${num(bal.settledBookings)} حجز مسوّى` : "جاري التحميل"}
                  icon={<Wallet className="size-4" />}
                  tone="green"
                />
                <KpiCard
                  label="صافي نصيب النادي"
                  value={bal ? money(bal.venueShare) : "…"}
                  hint={bal ? `بعد عمولة ${money(bal.commission)}` : undefined}
                  icon={<BadgePercent className="size-4" />}
                  tone="navy"
                />
                <KpiCard
                  label="المستحق للنادي دلوقتي"
                  value={bal ? money(bal.balance) : "…"}
                  hint={bal ? `تم تحويل: ${money(bal.paidOut)}` : undefined}
                  icon={<Banknote className="size-4" />}
                  tone={bal && bal.balance > 0 ? "amber" : "green"}
                />
                <KpiCard
                  label="عملاء النادي"
                  value={num(customers.length)}
                  hint={`${num(activePitches)} / ${num(v.pitches.length)} ملاعب فرعية نشطة`}
                  icon={<Users className="size-4" />}
                  tone="green"
                />
              </div>

              {/* 2-Column Main Data & Financial Summary (like image 2) */}
              <div className="grid lg:grid-cols-12 gap-4">
                {/* Right Column: Basic Info + Top Customer */}
                <div className="lg:col-span-7 flex flex-col gap-4">
                  <section className={`${card} rounded-2xl p-5 flex flex-col gap-4`}>
                    <div className="flex items-center justify-between border-b border-slate-100 pb-3">
                      <h2 className="text-[15px] font-extrabold text-slate-900">البيانات الأساسية للنادي</h2>
                      <span className="text-xs text-slate-500">أُضيف في {fmtDate(v.createdAtUtc)}</span>
                    </div>
                    <div className="grid sm:grid-cols-2 gap-3 text-sm">
                      <KV k="اسم النادي">{v.name}</KV>
                      <KV k="المدينة / المنطقة">{place.city(v.city)} — {place.area(v.area, v.city)}</KV>
                      <KV k="العنوان بالتفصيل">{v.address || "—"}</KV>
                      <KV k="هاتف النادي">
                        <span dir="ltr" className="font-mono inline-flex items-center gap-1">
                          <Phone className="size-3.5 text-slate-400" />
                          {v.phoneNumber || "—"}
                        </span>
                      </KV>
                      <KV k="اسم المالك">{v.ownerName || "مالك مسجل"}</KV>
                      <KV k="هاتف المالك">
                        <span dir="ltr" className="font-mono inline-flex items-center gap-1">
                          <Smartphone className="size-3.5 text-slate-400" />
                          {v.ownerPhone || "—"}
                        </span>
                      </KV>
                      <KV k="نظام العمولة">
                        {v.customCommissionEnabled
                          ? `${COMMISSION_TYPE_MAP[v.commissionType] ?? v.commissionType}${v.commissionRate != null ? ` (${num(v.commissionRate)})` : ""}`
                          : "عمولة المنصة الافتراضية"}
                      </KV>
                      <KV k="عدد الموظفين">{num(v.staffCount)}</KV>
                    </div>
                    {v.adminNote && (
                      <div className="rounded-xl bg-amber-50 border border-amber-200 px-3.5 py-2.5 text-xs text-amber-950">
                        <strong className="block mb-0.5">ملاحظة الإدارة:</strong>
                        {v.adminNote}
                      </div>
                    )}
                  </section>

                  {/* Top Customer Highlight */}
                  <section className={`${card} rounded-2xl p-5 flex flex-col gap-3`}>
                    <div className="flex items-center justify-between">
                      <div className="flex items-center gap-2">
                        <span className="size-8 rounded-xl bg-amber-50 text-amber-700 flex items-center justify-center">
                          <Crown className="size-4" />
                        </span>
                        <div>
                          <h2 className="text-[15px] font-extrabold text-slate-900">أكثر عميل حجزًا في النادي</h2>
                          <span className={`text-xs ${muted}`}>العميل الأعلى في عدد الحجوزات</span>
                        </div>
                      </div>
                      {topCustomer && (
                        <Pill tone="ok">
                          <Award className="size-3.5 inline ms-1" />
                          {num(topCustomer.totalBookings)} حجز
                        </Pill>
                      )}
                    </div>

                    {topCustomer ? (
                      <div className="grid sm:grid-cols-4 gap-3 rounded-xl bg-slate-50 border border-slate-200/80 p-3.5 text-xs">
                        <div>
                          <span className="text-slate-500 block">الاسم</span>
                          <strong className="text-sm font-bold text-slate-900">{topCustomer.name}</strong>
                        </div>
                        <div>
                          <span className="text-slate-500 block">رقم الهاتف</span>
                          <strong dir="ltr" className="text-sm font-mono font-bold text-slate-800">{topCustomer.phone}</strong>
                        </div>
                        <div>
                          <span className="text-slate-500 block">الحجوزات المؤكدة</span>
                          <strong className="text-sm font-bold text-emerald-700">{num(topCustomer.confirmedBookings)}</strong>
                        </div>
                        <div>
                          <span className="text-slate-500 block">إجمالي الإنفاق</span>
                          <strong className="text-sm font-extrabold text-slate-900">{money(topCustomer.totalSpent)}</strong>
                        </div>
                      </div>
                    ) : (
                      <div className="rounded-xl bg-slate-50 border border-dashed border-slate-200 p-4 text-center text-xs text-slate-500">
                        لا توجد حجوزات مسجلة لهذا النادي حتى الآن.
                      </div>
                    )}
                  </section>

                  {/* Pitches Quick Summary */}
                  {v.pitches.length > 0 && (
                    <section className={`${card} rounded-2xl p-5 flex flex-col gap-3`}>
                      <div className="flex items-center justify-between">
                        <h2 className="text-[15px] font-extrabold text-slate-900">الملاعب الفرعية ({num(v.pitches.length)})</h2>
                        <button type="button" onClick={() => setTab("pitches")} className="text-xs font-bold text-[#0F1B3D] hover:underline cursor-pointer">
                          عرض التفاصيل ←
                        </button>
                      </div>
                      <div className="grid sm:grid-cols-2 gap-2.5">
                        {v.pitches.map((p) => {
                          const stats = pitchStats.get(p.id) ?? { total: 0, confirmed: 0, revenue: 0, deposits: 0 };
                          return (
                            <div key={p.id} className="rounded-xl border border-slate-200/80 bg-slate-50/70 px-3 py-2.5 flex items-center justify-between gap-2 text-xs">
                              <div className="min-w-0">
                                <strong className="text-slate-900 block truncate">{p.name}</strong>
                                <span className="text-slate-500">
                                  {TURF_LABELS[p.turfType] ?? p.turfType} · {num(p.capacity)} ضد {num(p.capacity)}
                                </span>
                              </div>
                              <div className="text-left shrink-0">
                                <strong className="text-slate-900 block">{num(stats.total)} حجز</strong>
                                <span className="text-emerald-700 font-semibold">{money(stats.revenue)}</span>
                              </div>
                            </div>
                          );
                        })}
                      </div>
                    </section>
                  )}
                </div>

                {/* Left Column: Financial Summary Card (like image 2's ملخص الحساب) */}
                <section className={`${card} lg:col-span-5 rounded-2xl p-5 flex flex-col gap-4`}>
                  <div className="flex items-center justify-between border-b border-slate-100 pb-3">
                    <h2 className="text-[15px] font-extrabold text-slate-900">الملخص المالي للنادي</h2>
                    <Link href="/payouts" className="text-xs font-bold text-[#0F1B3D] hover:underline">
                      فتح صفحة المستحقات ←
                    </Link>
                  </div>

                  {statement.isLoading ? (
                    <span className="text-xs text-slate-500">جاري تحميل الملخص المالي…</span>
                  ) : bal ? (
                    <div className="flex flex-col gap-3 text-sm">
                      <div className="rounded-xl bg-slate-50 border border-slate-200/80 p-3 text-xs text-slate-700">
                        إجمالي الحجوزات المسوّاة ماليًا: <strong>{num(bal.settledBookings)} حجز</strong>
                      </div>
                      <div className="flex items-center justify-between py-1.5 border-b border-slate-100">
                        <span className="text-slate-600">إجمالي العرابين المحصلة</span>
                        <strong className="font-extrabold text-slate-900">{money(bal.depositsReceived)}</strong>
                      </div>
                      <div className="flex items-center justify-between py-1.5 border-b border-slate-100">
                        <span className="text-slate-600">عمولة المنصة</span>
                        <strong className="font-bold text-[#C7362A]">- {money(bal.commission)}</strong>
                      </div>
                      <div className="flex items-center justify-between py-1.5 border-b border-slate-100">
                        <span className="text-slate-600">صافي نصيب النادي</span>
                        <strong className="font-extrabold text-emerald-700">{money(bal.venueShare)}</strong>
                      </div>
                      <div className="flex items-center justify-between py-1.5 border-b border-slate-100">
                        <span className="text-slate-600">تم تحويله للنادي</span>
                        <strong className="font-bold text-slate-800">{money(bal.paidOut)}</strong>
                      </div>
                      <div className="flex items-center justify-between pt-2">
                        <span className="font-bold text-slate-900">الرصيد المستحق حاليًا</span>
                        <strong className={`text-lg font-extrabold ${bal.balance > 0 ? "text-amber-700" : "text-emerald-700"}`}>
                          {money(bal.balance)}
                        </strong>
                      </div>
                      <div className="pt-2 border-t border-slate-100 flex items-center justify-between text-xs text-slate-500">
                        <span>إجمالي قيمة الحجوزات المؤكدة (بالعربون والكاش)</span>
                        <strong className="text-slate-800">{money(bookingTotals.totalValue)}</strong>
                      </div>
                    </div>
                  ) : (
                    <span className="text-xs text-red-600">تعذر تحميل الملخص المالي.</span>
                  )}
                </section>
              </div>

              {/* Navigation Tabs for Detailed Lists */}
              <div className="flex flex-wrap items-center justify-between gap-3 pt-2">
                <Segmented label="الأقسام" items={TABS} value={tab} onChange={setTab} />
              </div>

              {/* Tab 1: All Venue Bookings */}
              {tab === "bookings" && (
                <Section title={`كل حجوزات النادي (${num(filteredBookings.length)})`}>
                  <div className="flex flex-wrap items-center gap-2 pb-2">
                    <div className="w-60">
                      <SearchBox value={bookingSearch} onChange={setBookingSearch} placeholder="رقم الحجز، اسم العميل، الموبايل..." />
                    </div>
                    <Select label="حالة الحجز" value={bookingStatus} onChange={setBookingStatus} options={BOOKING_STATUS_OPTIONS} />
                  </div>
                  {filteredBookings.length === 0 ? (
                    <span className={`text-sm ${muted}`}>
                      {bookingsQuery.isLoading ? "جاري تحميل الحجوزات…" : "لا توجد حجوزات مطابقة."}
                    </span>
                  ) : (
                    <Table<BookingRow>
                      caption="حجوزات النادي"
                      rows={filteredBookings}
                      rowKey={(b) => b.id}
                      columns={[
                      {
                        title: "الرقم",
                        cell: (b) => (
                          <div className="flex flex-col">
                            <span dir="ltr" className="font-mono font-bold text-slate-900">{b.reference}</span>
                            <span className="text-[11px] text-slate-500">{b.isManual ? "حجز يدوي" : "حجز تطبيق"}</span>
                          </div>
                        ),
                      },
                      {
                        title: "الملعب الفرعي",
                        cell: (b) => <span className="font-medium text-slate-800">{b.pitchName || "—"}</span>,
                      },
                      {
                        title: "العميل",
                        cell: (b) => (
                          <div className="flex flex-col">
                            <strong className="text-slate-900 text-xs">{b.customerName || "لاعب مسجل"}</strong>
                            {b.customerPhone && (
                              <span dir="ltr" className="text-[11px] font-mono text-slate-500">{b.customerPhone}</span>
                            )}
                          </div>
                        ),
                      },
                      {
                        title: "الميعاد",
                        cell: (b) => <span className="text-xs text-slate-700">{fmtDateTime(b.startUtc)}</span>,
                      },
                      {
                        title: "السعر / العربون",
                        cell: (b) => (
                          <div className="flex flex-col text-xs">
                            <strong className="text-slate-900">{money(b.totalPrice)}</strong>
                            <span className="text-slate-500">عربون: {money(b.depositAmount)}</span>
                          </div>
                        ),
                      },
                      {
                        title: "الحالة",
                        cell: (b) => (
                          <Pill tone={BOOKING_TONE[b.status] ?? "neutral"}>
                            {BOOKING_STATUS_MAP[b.status] ?? b.status}
                          </Pill>
                        ),
                      },
                    ]}
                    />
                  )}
                </Section>
              )}

              {/* Tab 2: Venue Customers */}
              {tab === "customers" && (
                <Section title={`عملاء النادي (${num(customers.length)})`}>
                  {customers.length === 0 ? (
                    <span className={`text-sm ${muted}`}>لا يوجد عملاء مسجلون لهذا النادي حتى الآن.</span>
                  ) : (
                    <Table<CustomerSummary>
                      caption="عملاء النادي"
                      rows={customers}
                      rowKey={(c) => c.key}
                      columns={[
                      {
                        title: "العميل",
                        cell: (c) => (
                          <div className="flex items-center gap-2">
                            {topCustomer?.key === c.key && (
                              <span className="size-6 rounded-lg bg-amber-100 text-amber-700 flex items-center justify-center shrink-0" title="أكثر عميل حجزًا">
                                <Crown className="size-3.5" />
                              </span>
                            )}
                            <div className="flex flex-col">
                              <strong className="text-slate-900">{c.name}</strong>
                              <span dir="ltr" className="text-xs font-mono text-slate-500">{c.phone}</span>
                            </div>
                          </div>
                        ),
                      },
                      {
                        title: "إجمالي الحجوزات",
                        cell: (c) => <strong className="text-slate-900">{num(c.totalBookings)}</strong>,
                      },
                      {
                        title: "المؤكدة",
                        cell: (c) => <span className="font-bold text-emerald-700">{num(c.confirmedBookings)}</span>,
                      },
                      {
                        title: "الملغاة / المنتهية",
                        cell: (c) => <span className="text-slate-500">{num(c.cancelledBookings)}</span>,
                      },
                      {
                        title: "إجمالي الإنفاق",
                        cell: (c) => <strong className="text-slate-900">{money(c.totalSpent)}</strong>,
                      },
                      {
                        title: "آخر حجز",
                        cell: (c) => <span className="text-xs text-slate-600">{fmtDateTime(c.lastBookingUtc)}</span>,
                      },
                    ]}
                    />
                  )}
                </Section>
              )}

              {/* Tab 3: Pitches Summary */}
              {tab === "pitches" && (
                <Section title={`ملخص الملاعب الفرعية (${num(v.pitches.length)})`}>
                  {v.pitches.length === 0 ? (
                    <span className={`text-sm ${muted}`}>لا توجد ملاعب فرعية مسجلة داخل هذا النادي.</span>
                  ) : (
                    <div className="grid sm:grid-cols-2 xl:grid-cols-3 gap-4">
                      {v.pitches.map((p) => {
                        const stats = pitchStats.get(p.id) ?? { total: 0, confirmed: 0, revenue: 0, deposits: 0 };
                        return (
                          <div key={p.id} className="rounded-2xl border border-slate-200 bg-slate-50/60 p-4 flex flex-col gap-3">
                            <div className="flex items-start justify-between gap-2">
                              <div className="flex items-center gap-2">
                                <span className="size-8 rounded-xl bg-emerald-100 text-emerald-800 flex items-center justify-center shrink-0">
                                  <LayoutGrid className="size-4" />
                                </span>
                                <div>
                                  <strong className="text-sm font-extrabold text-slate-900 block">{p.name}</strong>
                                  <span className="text-xs text-slate-500">
                                    {TURF_LABELS[p.turfType] ?? p.turfType} · {num(p.capacity)} ضد {num(p.capacity)}
                                  </span>
                                </div>
                              </div>
                              <Pill tone={p.isActive ? "ok" : "neutral"}>
                                {p.isActive ? <><Check className="size-3 inline ms-0.5" /> نشط</> : <><X className="size-3 inline ms-0.5" /> متوقف</>}
                              </Pill>
                            </div>

                            <div className="grid grid-cols-2 gap-2 pt-2 border-t border-slate-200/80 text-xs">
                              <div>
                                <span className="text-slate-500 block">إجمالي الحجوزات</span>
                                <strong className="text-sm font-bold text-slate-900">{num(stats.total)}</strong>
                              </div>
                              <div>
                                <span className="text-slate-500 block">المؤكد والمكتمل</span>
                                <strong className="text-sm font-bold text-emerald-700">{num(stats.confirmed)}</strong>
                              </div>
                              <div>
                                <span className="text-slate-500 block">قيمة الحجوزات</span>
                                <strong className="text-sm font-extrabold text-slate-900">{money(stats.revenue)}</strong>
                              </div>
                              <div>
                                <span className="text-slate-500 block">إجمالي العرابين</span>
                                <strong className="text-sm font-bold text-slate-800">{money(stats.deposits)}</strong>
                              </div>
                            </div>
                          </div>
                        );
                      })}
                    </div>
                  )}
                </Section>
              )}

              {/* Tab 4: Payouts & Complaints */}
              {tab === "finance" && (
                <div className="grid lg:grid-cols-2 gap-4">
                  <Section title="سجل التحويلات المالية للنادي">
                    {statement.data?.payouts?.length ? (
                      <ul className="divide-y divide-slate-100 text-sm">
                        {statement.data.payouts.map((p) => (
                          <li key={p.id} className="py-2.5 flex items-center justify-between gap-2">
                            <div>
                              <strong className="text-slate-900">{money(p.amount)}</strong>
                              <span className="text-xs text-slate-500 block">
                                {p.method} · <span dir="ltr" className="font-mono">{p.reference}</span>
                              </span>
                            </div>
                            <span className="text-xs text-slate-500">{fmtDate(p.paidAtUtc)}</span>
                          </li>
                        ))}
                      </ul>
                    ) : (
                      <span className={`text-sm ${muted}`}>لم يتم تسجيل تحويلات مالية لهذا النادي بعد.</span>
                    )}
                  </Section>

                  <Section title="الشكاوى المسجلة">
                    {complaints.data?.length ? (
                      <ul className="divide-y divide-slate-100 text-sm">
                        {complaints.data.map((c) => (
                          <li key={c.ticketId} className="py-2.5 flex flex-col gap-1">
                            <div className="flex items-center justify-between gap-2">
                              <strong className="text-slate-900 inline-flex items-center gap-1.5">
                                <MessageSquareWarning className="size-4 text-amber-600" />
                                {c.subject}
                              </strong>
                              <Pill tone="neutral">{c.status}</Pill>
                            </div>
                            <span className="text-xs text-slate-500">{fmtDateTime(c.createdAtUtc)}</span>
                          </li>
                        ))}
                      </ul>
                    ) : (
                      <span className={`text-sm ${muted}`}>لا توجد شكاوى مسجلة على هذا النادي.</span>
                    )}
                  </Section>
                </div>
              )}
            </>
          );
        }}
      </QueryState>

      <ReasonModal request={reason} onClose={() => setReason(null)} />
    </Page>
  );
}
