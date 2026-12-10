"use client";

import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { MessageCircle, ShieldBan, Trash2 } from "lucide-react";
import { Page, PageHeader, Pill, Tabs, btnDanger, btnOutline, btnPrimary, btnSmall, card, inputClass, muted } from "@/components/ui";
import { Pager, QueryState, fmtDateTime, useNotice } from "@/components/admin";
import { api, unwrap } from "@/lib/api";

type ChatTab = "messages" | "reports" | "bans";
const PAGE_SIZE = 50;
const chatApi = api as any;

type ChatPage<T> = { items: T[]; page: number; pageSize: number; totalCount: number };
type ChatReport = { id: string; status: string; reporterUserId: string; reason: string; createdAtUtc: string; message?: { body: string } | null };
type ChatMessage = { id: string; body: string; senderUserId: string; createdAtUtc: string; status: string };
type ChatBan = { id: string; userId: string; reason: string; createdAtUtc: string };

export default function ChatModerationPage() {
  const [tab, setTab] = useState<ChatTab>("reports");
  const notice = useNotice();
  return (
    <Page>
      <PageHeader title="مراقبة الشات" sub="مراجعة رسائل الفرق والمحادثة العامة، التعامل مع البلاغات، وإدارة الحظر. كل إجراء حساس بيتسجل." />
      <Tabs<ChatTab>
        tabs={[["reports", "البلاغات"], ["messages", "كل الرسائل"], ["bans", "المحظورين"]]}
        value={tab}
        onChange={(value) => { setTab(value); notice.clear(); }}
      />
      {notice.node}
      {tab === "reports" && <Reports notice={notice} />}
      {tab === "messages" && <Messages notice={notice} />}
      {tab === "bans" && <Bans notice={notice} />}
    </Page>
  );
}

type Notice = ReturnType<typeof useNotice>;

function Reports({ notice }: { notice: Notice }) {
  const queryClient = useQueryClient();
  const reports = useQuery({
    queryKey: ["chat-reports"],
    queryFn: () => unwrap<ChatPage<ChatReport>>(chatApi.GET("/api/v1/admin/chat/reports", { params: { query: { page: 1, pageSize: PAGE_SIZE } } })),
  });
  const review = useMutation({
    mutationFn: ({ id, status }: { id: string; status: "Actioned" | "Dismissed" }) =>
      unwrap(chatApi.POST("/api/v1/admin/chat/reports/{reportId}/review", { params: { path: { reportId: id } }, body: { status } })),
    onSuccess: async () => { notice.ok("تم حفظ قرار البلاغ."); await queryClient.invalidateQueries({ queryKey: ["chat-reports"] }); },
    onError: notice.fail,
  });
  return (
    <QueryState query={reports} isEmpty={(data) => data.items.length === 0} emptyTitle="لا توجد بلاغات على الشات" emptyDescription="كل البلاغات تمت مراجعتها أو لا توجد بلاغات حالياً." emptyIcon="check">
      {(data) => (
        <div className="flex flex-col gap-3">
          {data.items.map((report: any) => (
            <article key={report.id} className={`${card} rounded-[16px] p-4 flex flex-col gap-3`}>
              <div className="flex flex-wrap items-center gap-2">
                <Pill tone={report.status === "Open" ? "warn" : report.status === "Actioned" ? "bad" : "ok"}>{report.status}</Pill>
                <span className={`text-xs ${muted}`}>{fmtDateTime(report.createdAtUtc)}</span>
                <span className={`text-xs ${muted} ms-auto`}>المبلّغ: <bdi>{report.reporterUserId}</bdi></span>
              </div>
              <p className="text-sm">{report.reason}</p>
              {report.message && <div className="rounded-xl bg-[#F6F7FA] p-3 text-sm leading-7">{report.message.body}</div>}
              {report.status === "Open" && (
                <div className="flex flex-wrap gap-2">
                  <button type="button" className={btnDanger} disabled={review.isPending} onClick={() => review.mutate({ id: report.id, status: "Actioned" })}>حذف الرسالة واتخاذ إجراء</button>
                  <button type="button" className={btnOutline} disabled={review.isPending} onClick={() => review.mutate({ id: report.id, status: "Dismissed" })}>رفض البلاغ</button>
                </div>
              )}
            </article>
          ))}
        </div>
      )}
    </QueryState>
  );
}

function Messages({ notice }: { notice: Notice }) {
  const queryClient = useQueryClient();
  const [page, setPage] = useState(1);
  const messages = useQuery({
    queryKey: ["chat-messages", page],
    queryFn: () => unwrap<ChatPage<ChatMessage>>(chatApi.GET("/api/v1/admin/chat/messages", { params: { query: { page, pageSize: PAGE_SIZE } } })),
  });
  const remove = useMutation({
    mutationFn: (messageId: string) => unwrap(chatApi.POST("/api/v1/admin/chat/messages/{messageId}/delete", { params: { path: { messageId } }, body: { reason: "حذف من مراجعة الشات" } })),
    onSuccess: async () => { notice.ok("تم حذف الرسالة."); await queryClient.invalidateQueries({ queryKey: ["chat-messages"] }); },
    onError: notice.fail,
  });
  return (
    <QueryState query={messages} isEmpty={(data) => data.items.length === 0} emptyTitle="لا توجد رسائل محفوظة" emptyDescription="الرسائل الأقدم من ١٥ يوم يتم تنظيفها تلقائياً." emptyIcon="inbox">
      {(data) => (
        <div className={`${card} rounded-[16px] overflow-hidden`}>
          <div className="divide-y divide-[#EEF0F5]">
            {data.items.map((message: any) => (
              <div key={message.id} className="p-4 flex flex-wrap items-start gap-3">
                <MessageCircle className="size-5 text-ink mt-1" aria-hidden="true" />
                <div className="flex-1 min-w-[240px]">
                  <p className="text-sm leading-7 break-words">{message.body}</p>
                  <p className={`text-xs ${muted} mt-1`}>المرسل: <bdi>{message.senderUserId}</bdi> · {fmtDateTime(message.createdAtUtc)}</p>
                </div>
                {message.status !== "Deleted" && <button type="button" className={btnSmall} disabled={remove.isPending} onClick={() => remove.mutate(message.id)}><Trash2 className="size-4" /> حذف</button>}
              </div>
            ))}
          </div>
          <div className="p-3"><Pager page={data.page} pageSize={data.pageSize} total={data.totalCount} onChange={setPage} /></div>
        </div>
      )}
    </QueryState>
  );
}

function Bans({ notice }: { notice: Notice }) {
  const queryClient = useQueryClient();
  const [userId, setUserId] = useState("");
  const [reason, setReason] = useState("");
  const bans = useQuery({
    queryKey: ["chat-bans"],
    queryFn: () => unwrap<ChatPage<ChatBan>>(chatApi.GET("/api/v1/admin/chat/bans", { params: { query: { page: 1, pageSize: PAGE_SIZE } } })),
  });
  const ban = useMutation({
    mutationFn: () => unwrap(chatApi.POST("/api/v1/admin/chat/bans", { body: { userId: userId.trim(), roomId: null, reason: reason.trim(), expiresAtUtc: null } })),
    onSuccess: async () => { setUserId(""); setReason(""); notice.ok("تم حظر المستخدم من كل المحادثات."); await queryClient.invalidateQueries({ queryKey: ["chat-bans"] }); },
    onError: notice.fail,
  });
  const unban = useMutation({
    mutationFn: (banId: string) => unwrap(chatApi.DELETE("/api/v1/admin/chat/bans/{banId}", { params: { path: { banId } } })),
    onSuccess: async () => { notice.ok("تم فك الحظر."); await queryClient.invalidateQueries({ queryKey: ["chat-bans"] }); },
    onError: notice.fail,
  });
  return (
    <div className="flex flex-col gap-4">
      <div className={`${card} rounded-[16px] p-4 flex flex-wrap gap-3 items-end`}>
        <label className="flex-1 min-w-[260px] text-sm font-semibold">معرّف المستخدم<input className={`${inputClass} mt-1`} value={userId} onChange={(event) => setUserId(event.target.value)} placeholder="UUID" dir="ltr" /></label>
        <label className="flex-[2] min-w-[260px] text-sm font-semibold">سبب الحظر<input className={`${inputClass} mt-1`} value={reason} onChange={(event) => setReason(event.target.value)} placeholder="سبب واضح للحظر" /></label>
        <button type="button" className={btnPrimary} disabled={userId.trim().length < 10 || reason.trim().length < 5 || ban.isPending} onClick={() => ban.mutate()}><ShieldBan className="size-4" /> حظر من كل الشات</button>
      </div>
      <QueryState query={bans} isEmpty={(data) => data.items.length === 0} emptyTitle="لا يوجد مستخدمون محظورون" emptyDescription="قائمة الحظر العامة فارغة حالياً." emptyIcon="check">
        {(data) => <div className={`${card} rounded-[16px] divide-y divide-[#EEF0F5]`}>{data.items.map((item: any) => <div key={item.id} className="p-4 flex flex-wrap gap-3 items-center"><ShieldBan className="size-5 text-brand-red" /><div className="flex-1 min-w-[240px]"><bdi>{item.userId}</bdi><p className={`text-xs ${muted} mt-1`}>{item.reason} · {fmtDateTime(item.createdAtUtc)}</p></div><button type="button" className={btnOutline} disabled={unban.isPending} onClick={() => unban.mutate(item.id)}>فك الحظر</button></div>)}</div>}
      </QueryState>
    </div>
  );
}
