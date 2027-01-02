"use client";

import { TrashButton } from "@/components/TrashButton";
import React, { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import type { Schemas } from "@malabak/api-client";
import { KV, Page, PageHeader, Pill, ReasonModal, type ReasonRequest, SearchBox, btnDanger, btnOutline, btnSmall, card, muted } from "@/components/ui";
import { Drawer, Pager, QueryState, Section, Select, Table, fmtDate, fmtDateTime, num, useNotice, useListView } from "@/components/admin";
import { api, unwrap } from "@/lib/api";
import { useStepUp } from "@/lib/stepup";
import { ChevronLeft, LayoutGrid, ShieldCheck, Table2 } from "lucide-react";

type Row = Schemas["AdminUserListItem"];

const ROLES: [string, string][] = [
  ["", "كل الأدوار"],
  ["Player", "لاعب"],
  ["VenueOwner", "مالك ملعب"],
  ["VenueStaff", "موظف ملعب"],
  ["Admin", "أدمن"],
  ["SupportAgent", "دعم"],
  ["Finance", "مالية"],
];
const STATUSES: [string, string][] = [
  ["", "كل الحالات"],
  ["Active", "نشط"],
  ["Suspended", "موقوف"],
  ["Deleted", "محذوف"],
];
const ROLE_MAP = Object.fromEntries(ROLES);
const STATUS_MAP = Object.fromEntries(STATUSES);
const STATUS_TONE = { Active: "ok", Suspended: "bad", Deleted: "neutral" } as const;
const PAGE_SIZE = 25;

export default function UsersPage() {
  const [q, setQ] = useState("");
  const [role, setRole] = useState("");
  const [status, setStatus] = useState("");
  const [page, setPage] = useState(1);
  const [selected, setSelected] = useState<string | null>(null);
  const [viewMode, setViewMode] = useListView();

  const users = useQuery({
    queryKey: ["admin-users", q, role, status, page],
    queryFn: () =>
      unwrap(
        api.GET("/api/v1/admin/users", {
          params: { query: { q: q || undefined, role: role || undefined, status: status || undefined, page, pageSize: PAGE_SIZE } },
        }),
      ),
  });

  return (
    <Page>
      <PageHeader
        title="المستخدمين"
        sub="الأرقام مخفية في القائمة. فتح تفاصيل أي مستخدم بيتسجل في سجل التدقيق."
        count={users.data?.total}
      />
      
      <div className="flex flex-wrap gap-2.5 items-center justify-between bg-white p-3.5 rounded-2xl border border-[#EEF1F6] shadow-xs">
        <div className="flex flex-wrap items-center gap-2 flex-1 min-w-[280px]">
          <div className="w-full sm:w-72 shrink-0">
            <SearchBox value={q} onChange={(v) => { setQ(v); setPage(1); }} placeholder="ابحث باسم، رقم، إيميل أو ID..." />
          </div>
          <div className="w-36 sm:w-40 shrink-0">
            <Select label="الدور" value={role} onChange={(v) => { setRole(v); setPage(1); }} options={ROLES} />
          </div>
          <div className="w-36 sm:w-40 shrink-0">
            <Select label="الحالة" value={status} onChange={(v) => { setStatus(v); setPage(1); }} options={STATUSES} />
          </div>
          {(q || role || status) && (
            <button
              type="button"
              onClick={() => {
                setQ("");
                setRole("");
                setStatus("");
                setPage(1);
              }}
              className="text-xs font-bold text-slate-500 hover:text-slate-800 px-3 py-1.5 rounded-lg hover:bg-slate-100 transition-colors cursor-pointer"
            >
              إعادة ضبط
            </button>
          )}
        </div>

        <div className="inline-flex rounded-xl bg-slate-100 p-1 border border-slate-200 shrink-0">
          <button
            type="button"
            className={`inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-bold transition-all ${
              viewMode === "cards" ? "bg-white text-slate-900 shadow-xs" : "text-[#5B6475] hover:text-slate-900"
            }`}
            onClick={() => setViewMode("cards")}
          >
            <LayoutGrid className="size-3.5" />
            بطاقات
          </button>
          <button
            type="button"
            className={`inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-bold transition-all ${
              viewMode === "table" ? "bg-white text-slate-900 shadow-xs" : "text-[#5B6475] hover:text-slate-900"
            }`}
            onClick={() => setViewMode("table")}
          >
            <Table2 className="size-3.5" />
            جدول
          </button>
        </div>
      </div>

      <QueryState
        query={users}
        isEmpty={(d) => d.items.length === 0}
        emptyTitle="لم يتم العثور على أي مستخدمين"
        emptyDescription={q || role || status ? "لا يوجد مستخدمون يطابقون معايير البحث أو الفلتر المحدد. يمكنك مسح البحث أو تغيير الفلتر." : "لا يوجد مستخدمون مسجلون في النظام حتى الآن."}
        emptyIcon={q || role || status ? "search" : "users"}
        emptyAction={
          q || role || status
            ? {
                label: "إعادة ضبط البحث والفلاتر",
                onClick: () => {
                  setQ("");
                  setRole("");
                  setStatus("");
                  setPage(1);
                },
                variant: "outline",
              }
            : undefined
        }
      >
        {(data) => (
          <>
            {viewMode === "cards" ? (
              <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-5 sm:gap-6">
                {data.items.map((r) => {
                  const isSelected = selected === r.id;
                  return (
                    <div
                      key={r.id}
                      onClick={() => setSelected(r.id)}
                      className={`rounded-2xl p-5 flex flex-col justify-between gap-4 border bg-white transition-all duration-200 cursor-pointer group hover:shadow-lg hover:border-slate-300 relative ${
                        isSelected
                          ? "border-ink ring-2 ring-ink/15 shadow-md bg-slate-50/40"
                          : "border-slate-200/90 shadow-[0_1px_3px_rgba(15,23,42,0.04)]"
                      }`}
                    >
                      {/* Top: Name & Status */}
                      <div className="flex items-start justify-between gap-3">
                        <div className="flex flex-col gap-1.5 min-w-0">
                          <strong className="text-base font-bold text-slate-900 truncate">{r.fullName}</strong>
                          {r.isMalabakMemberVerified && (
                            <span className="inline-flex items-center gap-1 text-[11px] font-bold text-sky-700">
                              <ShieldCheck className="size-3.5" /> عضو ملعبك موثق
                            </span>
                          )}
                          <div className="flex flex-wrap gap-1">
                            {r.roles.map((x) => (
                              <span key={x} className="text-[11px] px-2 py-0.5 rounded-md font-semibold bg-slate-100 text-slate-700 border border-slate-200/60">
                                {ROLE_MAP[x] ?? x}
                              </span>
                            ))}
                          </div>
                        </div>
                        <Pill tone={STATUS_TONE[r.status as keyof typeof STATUS_TONE] ?? "neutral"}>
                          {STATUS_MAP[r.status] ?? r.status}
                        </Pill>
                      </div>

                      {/* Contact Info */}
                      <div className="flex flex-col gap-2 p-3 rounded-xl bg-slate-50/80 border border-slate-200/70 text-xs">
                        <div className="flex items-center justify-between gap-2">
                          <span className="text-slate-500 font-medium">رقم الهاتف</span>
                          <span dir="ltr" className="font-mono font-semibold text-slate-800">{r.maskedPhone}</span>
                        </div>
                        <div className="flex items-center justify-between gap-2">
                          <span className="text-slate-500 font-medium">البريد الإلكتروني</span>
                          <span className="font-medium text-slate-800 truncate max-w-[180px]">{r.email ?? "—"}</span>
                        </div>
                      </div>

                      {/* Footer */}
                      <div className="w-full pt-1 border-t border-slate-100 flex items-center justify-between gap-2 text-xs">
                        <span className="text-[11px] text-slate-500 font-semibold">انضم: {fmtDate(r.createdAtUtc)}</span>
                        <div className="py-1.5 px-3 rounded-lg bg-slate-50 group-hover:bg-slate-100 border border-slate-200/70 text-slate-700 group-hover:text-slate-900 font-bold flex items-center gap-1 transition-colors">
                          <span>عرض الملف</span>
                          <ChevronLeft className="size-3.5 group-hover:-translate-x-0.5 transition-transform" />
                        </div>
                      </div>
                    </div>
                  );
                })}
              </div>
            ) : (
              <Table<Row>
                caption="المستخدمين"
                rows={data.items}
                rowKey={(r) => r.id}
                selected={selected}
                onSelect={(r) => setSelected(r.id)}
                columns={[
                  { title: "الاسم", cell: (r) => <strong>{r.fullName}</strong> },
                  { title: "عضوية ملعبك", cell: (r) => r.isMalabakMemberVerified ? <Pill tone="ok">موثق</Pill> : <span className={muted}>غير موثق</span> },
                  { title: "الرقم", cell: (r) => <span dir="ltr" className="font-inter">{r.maskedPhone}</span> },
                  { title: "الإيميل", cell: (r) => r.email ?? "—" },
                  { title: "الأدوار", cell: (r) => r.roles.map((x) => ROLE_MAP[x] ?? x).join("، ") },
                  { title: "الحالة", cell: (r) => <Pill tone={STATUS_TONE[r.status as keyof typeof STATUS_TONE] ?? "neutral"}>{STATUS_MAP[r.status] ?? r.status}</Pill> },
                  { title: "التسجيل", cell: (r) => fmtDate(r.createdAtUtc) },
                ]}
              />
            )}
            <Pager page={page} pageSize={PAGE_SIZE} total={data.total} onChange={setPage} />
          </>
        )}
      </QueryState>
      <UserDrawer userId={selected} onClose={() => setSelected(null)} />
    </Page>
  );
}

function UserDrawer({ userId, onClose }: { userId: string | null; onClose: () => void }) {
  const queryClient = useQueryClient();
  const stepUp = useStepUp();
  const notice = useNotice();
  const [reason, setReason] = useState<ReasonRequest | null>(null);
  const [code, setCode] = useState<Schemas["ImpersonationCodeDto"] | null>(null);

  const detail = useQuery({
    queryKey: ["admin-user", userId],
    enabled: !!userId,
    queryFn: () => unwrap(api.GET("/api/v1/admin/users/{userId}", { params: { path: { userId: userId! } } })),
  });
  const history = useQuery({
    queryKey: ["admin-user-history", userId],
    enabled: !!userId,
    queryFn: () => unwrap(api.GET("/api/v1/admin/users/{userId}/history", { params: { path: { userId: userId! } } })),
  });
  const currentPermissions = useQuery({
    queryKey: ["admin-current-permissions"],
    queryFn: () => unwrap(api.GET("/api/v1/me/permissions")),
    staleTime: 5 * 60_000,
  });
  const canManageVerification = currentPermissions.data?.permissions?.includes("admin.users.malabak-member-verification.manage") ?? false;

  const refresh = () => queryClient.invalidateQueries({ queryKey: ["admin-user"] }).then(() => queryClient.invalidateQueries({ queryKey: ["admin-users"] }));
  const action = useMutation({
    mutationFn: async ({ kind, text }: { kind: "suspend" | "reactivate" | "revoke" | "impersonate" | "verify" | "unverify"; text: string }) => {
      const path = { userId: userId! };
      if (kind === "verify" || kind === "unverify") {
        return stepUp((headers) => unwrap(api.PUT("/api/v1/admin/users/{userId}/malabak-member-verification", {
          params: { path },
          headers,
          body: { isVerified: kind === "verify", reason: text },
        })));
      }
      if (kind === "suspend") return stepUp((headers) => unwrap(api.POST("/api/v1/admin/users/{userId}/suspend", { params: { path }, headers, body: { reason: text } })));
      if (kind === "reactivate") return unwrap(api.POST("/api/v1/admin/users/{userId}/reactivate", { params: { path }, body: { reason: text } }));
      if (kind === "revoke") return unwrap(api.POST("/api/v1/admin/users/{userId}/sessions/revoke", { params: { path }, body: { reason: text } }));
      const issued = await stepUp((headers) => unwrap(api.POST("/api/v1/admin/impersonate", { headers, body: { userId: userId!, reason: text } })));
      setCode(issued);
      return issued;
    },
    onSuccess: async (_, { kind }) => {
      notice.ok({ suspend: "اتوقف الحساب واتقفلت كل جلساته.", reactivate: "اترفع الإيقاف.", revoke: "اتقفلت كل جلسات المستخدم.", impersonate: "الكود جاهز (صالح ٦٠ ثانية).", verify: "تم توثيق عضوية ملعبك.", unverify: "تم إلغاء توثيق العضوية." }[kind]);
      await refresh();
    },
    onError: notice.fail,
  });

  const ask = (kind: "suspend" | "reactivate" | "revoke" | "impersonate" | "verify" | "unverify", title: string, body: string, confirmLabel: string) =>
    setReason({ title, body, confirmLabel, onConfirm: (text) => action.mutate({ kind, text }) });

  return (
    <Drawer title="تفاصيل المستخدم" open={!!userId} onClose={() => { setCode(null); notice.clear(); onClose(); }}>
      {notice.node}
      <QueryState query={detail}>
        {(u) => (
          <>
            <div className={`${card} rounded-[16px] p-4 flex flex-col gap-2`}>
              <strong className="text-[17px]">{u.fullName}</strong>
              <KV k="الرقم"><span dir="ltr" className="font-inter">{u.phoneNumber}</span></KV>
              <KV k="الإيميل">{u.email ?? "—"}</KV>
              <KV k="الأدوار">{u.roles.map((x) => ROLE_MAP[x] ?? x).join("، ")}</KV>
              <KV k="عضوية ملعبك">{u.isMalabakMemberVerified ? <Pill tone="ok">موثق</Pill> : <Pill tone="neutral">غير موثق</Pill>}</KV>
              <KV k="الحالة"><Pill tone={STATUS_TONE[u.status as keyof typeof STATUS_TONE] ?? "neutral"}>{STATUS_MAP[u.status] ?? u.status}</Pill>{u.suspensionReason ? ` — ${u.suspensionReason}` : ""}</KV>
              <KV k="المنطقة">{[u.city, u.area].filter(Boolean).join("، ") || "—"}</KV>
              <KV k="التحقق بخطوتين">{u.twoFactorEnabled ? "مفعّل" : "مش مفعّل"}</KV>
              <KV k="جلسات نشطة">{num(u.activeSessions)} (آخر نشاط {fmtDateTime(u.lastActivityAtUtc)})</KV>
              <KV k="تاريخ التسجيل">{fmtDate(u.createdAtUtc)}</KV>
            </div>
            <div className="flex flex-wrap gap-2">
              {canManageVerification && u.status !== "Deleted" && (
                <button
                  type="button"
                  className={u.isMalabakMemberVerified ? btnOutline : btnSmall}
                  onClick={() => ask(
                    u.isMalabakMemberVerified ? "unverify" : "verify",
                    u.isMalabakMemberVerified ? "إلغاء توثيق عضو ملعبك" : "توثيق عضو ملعبك",
                    u.isMalabakMemberVerified
                      ? "هيتشال من الحساب شارة عضو ملعبك، ومش هيقدر يشارك روابط في الشات العام. اكتب سبب إلغاء التوثيق."
                      : "الشارة هتسمح للحساب بمشاركة روابط في الشات العام. اتأكد من هوية العضو واكتب سبب التوثيق.",
                    u.isMalabakMemberVerified ? "إلغاء التوثيق" : "توثيق العضو",
                  )}
                >
                  <span className="inline-flex items-center gap-1.5"><ShieldCheck className="size-4" />{u.isMalabakMemberVerified ? "إلغاء توثيق العضو" : "توثيق عضو ملعبك"}</span>
                </button>
              )}
              {u.status === "Active" && (
                <button type="button" className={btnDanger} onClick={() => ask("suspend", "إيقاف الحساب", "المستخدم هيتقفل من كل الأجهزة ومش هيقدر يدخل لحد ما ترفع الإيقاف.", "إيقاف")}>
                  إيقاف الحساب
                </button>
              )}
              {u.status === "Suspended" && (
                <button type="button" className={btnOutline} onClick={() => ask("reactivate", "رفع الإيقاف", "الحساب هيرجع يشتغل عادي.", "رفع الإيقاف")}>
                  رفع الإيقاف
                </button>
              )}
              {u.status !== "Deleted" && !u.roles.some((r) => ["Admin", "SuperAdmin", "SupportAgent", "Finance"].includes(r)) && (
                <TrashButton kind="user" id={u.id} name={u.fullName} onDeleted={onClose} />
              )}
              {u.status !== "Deleted" && (
                <button type="button" className={btnSmall} onClick={() => ask("revoke", "قفل كل الجلسات", "مفيد لو الحساب اتسرق. المستخدم هيسجّل دخول تاني.", "قفل الجلسات")}>
                  قفل كل الجلسات
                </button>
              )}
              {u.status === "Active" && (
                u.roles.some((r) => ["Admin", "SuperAdmin", "SupportAgent", "Finance", "Staff"].includes(r)) ? (
                  <span className="text-xs text-[#5B6475] py-2 px-3 bg-slate-100 rounded-xl border border-slate-200 flex items-center gap-1 font-medium">
                    <ShieldCheck className="size-3.5 shrink-0" />
                    حساب إداري (الدخول للمساعدة مخصص للعملاء فقط)
                  </span>
                ) : (
                  <button
                    type="button"
                    className={btnSmall}
                    onClick={() => ask("impersonate", "الدخول بصفة المستخدم", "هتاخد كود صالح ٦٠ ثانية لمرة واحدة. العميل هيوصله إشعار، ومفيش تغيير باسورد أو رقم أو بيانات دفع.", "إصدار كود")}
                  >
                    دخول للمساعدة
                  </button>
                )
              )}
            </div>
            {code && (
              <div className={`${card} rounded-[16px] p-4 flex flex-col gap-2 border-2 border-brand-red`}>
                <strong>كود الدخول (مرة واحدة، {num(code.expiresInSeconds)} ثانية)</strong>
                <code dir="ltr" className="font-inter text-[12px] break-all bg-[#F6F7FA] rounded-lg p-2 select-all">{code.code}</code>
                <span className={`text-xs ${muted}`}>افتح تطبيق الملاعب على /impersonate والصق الكود. الجلسة ١٥ دقيقة وفيها بانر واضح.</span>
              </div>
            )}
          </>
        )}
      </QueryState>
      <Section title="السجل">
        <QueryState query={history}>
          {(parts) => (
            <div className="flex flex-col gap-3">
              {parts.map((part) => (
                <div key={part.source} className={`${card} rounded-[14px] p-3 flex flex-col gap-1.5`}>
                  <strong className="text-sm">{part.source === "bookings" ? "الحجوزات" : "المجتمع"} ({num(part.total)})</strong>
                  <span className={`text-xs ${muted}`}>{Object.entries(part.counts).map(([k, v]) => `${k}: ${num(v)}`).join(" · ") || "—"}</span>
                  {part.recent.map((item) => (
                    <div key={`${item.kind}-${item.detail}-${item.occurredAtUtc}`} className="flex justify-between text-[13px] border-t border-[#EEF0F5] pt-1.5">
                      <span>{item.reference}</span>
                      <span className={muted}>{item.status} · {fmtDate(item.occurredAtUtc)}</span>
                    </div>
                  ))}
                </div>
              ))}
            </div>
          )}
        </QueryState>
      </Section>
      <ReasonModal request={reason} onClose={() => setReason(null)} />
    </Drawer>
  );
}
