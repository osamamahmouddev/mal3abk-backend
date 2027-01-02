"use client";

import { VENUE_SURFACE } from "@/lib/notification-surface";
import { notificationTarget } from "@/lib/notification-links";
import React, { useState } from "react";
import { useRouter } from "next/navigation";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import type { Schemas } from "@malabak/api-client";
import { Page, Switch, Toast, card, chip, muted, toArabicDigits } from "@/components/ui";
import { api, unwrap } from "@/lib/api";
import { BellOff, CalendarCheck, Megaphone, ReceiptText, RefreshCw, ShieldAlert, Users, type LucideIcon } from "lucide-react";
import { Pitch } from "@/components/icons";

type Filter = "all" | "unread";

const CATEGORY: Record<string, { value: Schemas["NotificationCategory"]; label: string; icon: [LucideIcon | typeof Pitch, string] }> = {
  Bookings: { value: 0, label: "الحجوزات", icon: [CalendarCheck, "bg-[#E5F5EB] text-[#1B6E3E]"] },
  Payments: { value: 1, label: "المدفوعات وإثباتات الدفع", icon: [ReceiptText, "bg-[#FEF3D6] text-[#7A4D00]"] },
  Venues: { value: 2, label: "الملعب والمراجعة", icon: [Pitch, "bg-[#E8EEF9] text-[#0F1B3D]"] },
  Teams: { value: 3, label: "الفرق", icon: [Users, "bg-[#EEF0F5] text-[#3B4352]"] },
  Security: { value: 4, label: "أمان الحساب", icon: [ShieldAlert, "bg-[#FDECEA] text-[#A8261C]"] },
  Marketing: { value: 5, label: "عروض وأخبار", icon: [Megaphone, "bg-[#EEF0F5] text-[#3B4352]"] },
};

function timeAgo(iso: string) {
  const minutes = Math.round((Date.now() - new Date(iso).getTime()) / 60_000);
  if (minutes < 1) return "دلوقتي";
  if (minutes < 60) return `من ${toArabicDigits(minutes)} دقيقة`;
  const hours = Math.round(minutes / 60);
  if (hours < 24) return `من ${toArabicDigits(hours)} ساعة`;
  return new Date(iso).toLocaleDateString("ar-EG", { day: "numeric", month: "long" });
}

export default function NotificationsPage() {
  const router = useRouter();
  const queryClient = useQueryClient();
  const [tab, setTab] = useState<"inbox" | "prefs">("inbox");
  const [filter, setFilter] = useState<Filter>("all");
  const [toast, setToast] = useState<string | null>(null);

  const page = useQuery({
    queryKey: ["notifications", "list"],
    queryFn: () => unwrap(api.GET("/api/v1/me/notifications", { params: { query: { page: 1, pageSize: 50, surface: VENUE_SURFACE, arabic: true } as any } })),
  });
  const refresh = () => queryClient.invalidateQueries({ queryKey: ["notifications"] });

  const markRead = useMutation({
    mutationFn: (id: string) => unwrap(api.POST("/api/v1/me/notifications/{id}/read", { params: { path: { id } } })),
    onSuccess: refresh,
    onError: (error: Error) => setToast(error.message || "ماقدرناش نحدّث حالة الإشعار."),
  });
  const readAll = useMutation({
    mutationFn: () => unwrap(api.POST("/api/v1/me/notifications/read-all", { params: { query: { surface: VENUE_SURFACE } } })),
    onSuccess: async () => {
      await refresh();
      setToast("كل الإشعارات اتعلّم عليها مقروءة.");
    },
    onError: (error: Error) => setToast(error.message || "ماقدرناش نعلّم الإشعارات كمقروءة."),
  });

  const items = (page.data?.items ?? []).filter((n) => filter === "all" || !n.isRead);
  const unread = page.data?.unreadCount ?? 0;

  const open = (n: Schemas["NotificationDto"]) => {
    if (!n.isRead) markRead.mutate(n.id);
    const target = notificationTarget(n);
    if (target) router.push(target);
  };

  return (
    <Page>
        <section className="relative isolate overflow-hidden rounded-[26px] bg-[#0F1B3D] px-5 py-6 text-white shadow-[0_18px_42px_-28px_rgba(15,27,61,0.7)] sm:px-7 sm:py-7">
          <div aria-hidden="true" className="absolute -left-12 -top-20 -z-10 size-56 rounded-full bg-[#536CA7]/30 blur-3xl" />
          <div className="flex flex-col gap-5 sm:flex-row sm:items-center sm:justify-between">
            <div className="flex items-start gap-4">
              <span className="grid size-12 shrink-0 place-items-center rounded-2xl border border-white/10 bg-white/[0.08] text-white"><Megaphone className="size-5" /></span>
              <div>
                <span className="text-xs font-semibold text-white/60">مركز التنبيهات</span>
                <h1 className="mt-1 text-2xl font-extrabold tracking-tight sm:text-[30px]">الإشعارات</h1>
                <p className="mt-1 max-w-xl text-sm leading-6 text-white/65">كل جديد عن الحجوزات والمدفوعات وإدارة الملعب في مكان واحد.</p>
              </div>
            </div>
            <div className="flex flex-wrap items-center gap-2 sm:justify-end">
              <span className="rounded-2xl border border-white/10 bg-white/[0.08] px-4 py-2.5 text-sm text-white/75">غير مقروء <strong className="mr-2 text-lg text-white">{toArabicDigits(unread)}</strong></span>
        {tab === "inbox" && (
          <button type="button" disabled={page.isFetching} onClick={() => page.refetch()} className="min-h-[42px] px-4 rounded-xl border border-white/15 bg-white/[0.08] text-white text-[13px] font-semibold inline-flex items-center gap-2 hover:bg-white/[0.14] transition-colors disabled:opacity-60">
            <RefreshCw className={`size-4 ${page.isFetching ? "animate-spin" : ""}`} />
            تحديث الوارد
          </button>
        )}
        {tab === "inbox" && unread > 0 && (
          <button
            type="button"
            disabled={readAll.isPending}
            onClick={() => readAll.mutate()}
            className="min-h-[42px] px-4 rounded-xl bg-white text-navy-900 text-[13px] font-bold hover:bg-white/90 transition-colors"
          >
            علّم الكل مقروء
          </button>
        )}
            </div>
          </div>
        </section>

      <div role="tablist" className="flex w-fit gap-1 rounded-2xl border border-[#DFE5EF] bg-white p-1.5 shadow-sm">
        {(
          [
            ["inbox", `الوارد${unread ? ` (${toArabicDigits(unread)})` : ""}`],
            ["prefs", "تفضيلات الإشعارات"],
          ] as const
        ).map(([id, label]) => (
          <button
            key={id}
            type="button"
            role="tab"
            aria-selected={tab === id}
            onClick={() => setTab(id)}
            className={`min-h-[40px] px-4 rounded-xl text-sm transition-all ${
              tab === id ? "bg-navy-900 text-white font-bold shadow-sm" : `${muted} font-medium hover:bg-slate-50`
            }`}
          >
            {label}
          </button>
        ))}
      </div>

      {tab === "inbox" && (
        <>
          <div className="flex gap-1.5">
            {(
              [
                ["all", "الكل"],
                ["unread", "غير مقروء"],
              ] as const
            ).map(([id, label]) => (
              <button key={id} type="button" aria-pressed={filter === id} onClick={() => setFilter(id)} className={chip(filter === id, "min-h-[36px] px-3.5 rounded-[10px] text-[13px]")}>
                {label}
              </button>
            ))}
          </div>
          <section className={`${card} rounded-[20px] overflow-hidden`} aria-live="polite">
            {page.isLoading && <div className="h-20 m-4 rounded-xl skeleton-shimmer" />}
            {page.isError && (
              <div className="px-6 py-12 flex flex-col items-center gap-3 text-center animate-fade-in">
                <span className="grid place-items-center size-12 rounded-2xl bg-[#FDECEA] text-[#A8261C]"><BellOff className="size-6" /></span>
                <strong className="text-[15px]">تعذّر تحميل الإشعارات</strong>
                <span className={`text-[13px] ${muted}`}>جرّب التحديث مرة تانية. الإشعارات لسه محفوظة.</span>
                <button type="button" onClick={() => page.refetch()} className="min-h-10 px-4 rounded-xl bg-navy-900 text-white text-sm font-semibold hover:bg-navy-800 transition-colors">إعادة المحاولة</button>
              </div>
            )}
            {!page.isLoading && !page.isError && items.length === 0 && (
              <div className="px-6 py-14 flex flex-col items-center gap-3 text-center animate-fade-in">
                <span className="grid place-items-center size-14 rounded-2xl bg-[#F3F5F9] text-[#8A93A3]">
                  <BellOff className="size-7" strokeWidth={1.5} />
                </span>
                <strong className="text-[15px]">{filter === "unread" ? "كله مقروء" : "مفيش إشعارات"}</strong>
                <span className={`text-[13px] ${muted}`}>أي حجز جديد أو إيصال عربون هيوصلك هنا على طول.</span>
              </div>
            )}
            {items.map((n) => {
              const [Icon, tone] = CATEGORY[n.category]?.icon ?? [Megaphone, "bg-[#EEF0F5] text-[#3B4352]"];
              return (
                <button
                  key={n.id}
                  type="button"
                  onClick={() => open(n)}
                  className={`w-full text-right flex gap-3 px-4 py-4 border-b border-[#E7EBF2] last:border-b-0 hover:bg-[#F8FAFD] transition-colors duration-150 cursor-pointer focus-visible:bg-[#F8FAFD] ${
                    n.isRead ? "" : "bg-[#F7F9FD]"
                  }`}
                >
                  <span className={`w-10 h-10 rounded-xl shrink-0 flex items-center justify-center ${tone}`}>
                    <Icon className="size-[18px]" strokeWidth={1.75} />
                  </span>
                  <span className="flex-1 min-w-0 flex flex-col gap-0.5">
                    <span className="flex items-center gap-2">
                      <span className={`text-sm ${n.isRead ? "font-semibold" : "font-bold text-slate-900"}`}>{n.title}</span>
                      {!n.isRead && (
                        <span className="relative flex h-2 w-2" aria-label="غير مقروء">
                          <span className="animate-live-ping absolute inline-flex h-full w-full rounded-full bg-brand-red opacity-75" />
                          <span className="relative inline-flex rounded-full h-2 w-2 bg-brand-red" />
                        </span>
                      )}
                    </span>
                    <span className="text-[13px] text-[#333B4A] leading-[1.6]">{n.body}</span>
                    <span className={`text-xs ${muted}`}>{timeAgo(n.createdAtUtc)}</span>
                  </span>
                </button>
              );
            })}
          </section>
        </>
      )}

      {tab === "prefs" && <Preferences onMessage={setToast} />}

      <Toast message={toast} onClose={() => setToast(null)} />
    </Page>
  );
}

function Preferences({ onMessage }: { onMessage: (message: string) => void }) {
  const prefs = useQuery({
    queryKey: ["notification-preferences"],
    queryFn: () => unwrap(api.GET("/api/v1/me/notification-preferences")),
  });
  const update = useMutation({
    mutationFn: ({ category, inAppEnabled, pushEnabled }: { category: string; inAppEnabled: boolean; pushEnabled: boolean }) =>
      unwrap(
        api.PUT("/api/v1/me/notification-preferences/{category}", {
          params: { path: { category: CATEGORY[category].value } },
          body: { inAppEnabled, pushEnabled },
        }),
      ),
    onSuccess: () => prefs.refetch(),
    onError: (e: Error) => onMessage(e.message),
  });

  return (
    <section className={`${card} rounded-[20px] px-5 py-2`}>
      <div className={`hidden sm:flex gap-3 py-2 text-xs font-semibold ${muted}`}>
        <span className="flex-1">النوع</span>
        <span className="w-24 text-center">في اللوحة</span>
        <span className="w-24 text-center">إشعار الموبايل</span>
      </div>
      {(prefs.data ?? []).map((p) => (
        <div key={p.category} className="flex flex-wrap items-center gap-3 py-3 border-t border-[#EEF0F5]">
          <span className="flex-1 min-w-[180px] flex flex-col">
            <span className="text-sm font-bold">{CATEGORY[p.category]?.label ?? p.category}</span>
            {!p.canDisable && <span className={`text-xs ${muted}`}>تنبيهات الأمان بتفضل شغالة دايماً</span>}
          </span>
          <span className="w-24 flex justify-center">
            <Switch
              on={p.inAppEnabled}
              label={`${CATEGORY[p.category]?.label} في اللوحة`}
              disabled={!p.canDisable || update.isPending}
              onToggle={() => update.mutate({ category: p.category, inAppEnabled: !p.inAppEnabled, pushEnabled: p.pushEnabled })}
            />
          </span>
          <span className="w-24 flex justify-center">
            <Switch
              on={p.pushEnabled}
              label={`${CATEGORY[p.category]?.label} على الموبايل`}
              disabled={!p.canDisable || update.isPending}
              onToggle={() => update.mutate({ category: p.category, inAppEnabled: p.inAppEnabled, pushEnabled: !p.pushEnabled })}
            />
          </span>
        </div>
      ))}
    </section>
  );
}
