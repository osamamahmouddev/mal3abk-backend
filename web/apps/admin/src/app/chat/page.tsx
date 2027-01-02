"use client";

import { useSearchParams } from "next/navigation";
import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
    Check,
    ChevronDown,
    MessageCircle,
    Search,
    ShieldBan,
    Trash2,
    X,
} from "lucide-react";
import {
    Page,
    PageHeader,
    Pill,
    Tabs,
    btnDanger,
    btnOutline,
    btnPrimary,
    btnSmall,
    card,
    inputClass,
    muted,
} from "@/components/ui";
import { Pager, QueryState, fmtDateTime, useNotice } from "@/components/admin";
import { api, unwrap } from "@/lib/api";

type ChatTab = "messages" | "reports" | "bans";
type MessageScope = "all" | "global" | "teams";
const PAGE_SIZE = 50;
const chatApi = api as any;

type ChatPage<T> = {
    items: T[];
    page: number;
    pageSize: number;
    totalCount: number;
};
type ChatReport = {
    id: string;
    status: string;
    reporterUserId: string;
    reason: string;
    createdAtUtc: string;
    message?: { body: string } | null;
};
type ChatMessage = {
    id: string;
    body: string;
    senderUserId: string;
    senderName?: string | null;
    createdAtUtc: string;
    status: string;
    isGlobal?: boolean;
    teamName?: string | null;
};
type ChatBan = {
    id: string;
    userId: string;
    reason: string;
    createdAtUtc: string;
};
type UserOption = {
    id: string;
    fullName: string;
    maskedPhone?: string | null;
    email?: string | null;
};

export default function ChatModerationPage() {
    const [tab, setTab] = useState<ChatTab>("messages");
    const notice = useNotice();
    const searchParams = useSearchParams();
    const teamId = searchParams.get("teamId") || undefined;
    const teamName = searchParams.get("teamName") || undefined;
    return (
        <Page>
            <PageHeader
                title="مراقبة الشات"
                sub="مراجعة رسائل الفرق والمحادثة العامة، التعامل مع البلاغات، وإدارة الحظر. كل إجراء حساس بيتسجل."
            />
            <Tabs<ChatTab>
                tabs={[
                    ["messages", "كل الرسائل"],
                    ["bans", "المحظورين"],
                    ["reports", "البلاغات"],
                ]}
                value={tab}
                onChange={(value) => {
                    setTab(value);
                    notice.clear();
                }}
            />
            {notice.node}
            {tab === "reports" && <Reports notice={notice} />}
            {tab === "messages" && <Messages notice={notice} teamId={teamId} teamName={teamName} />}
            {tab === "bans" && <Bans notice={notice} />}
        </Page>
    );
}

type Notice = ReturnType<typeof useNotice>;

function Reports({ notice }: { notice: Notice }) {
    const queryClient = useQueryClient();
    const reports = useQuery({
        queryKey: ["chat-reports"],
        queryFn: () =>
            unwrap<ChatPage<ChatReport>>(
                chatApi.GET("/api/v1/admin/chat/reports", {
                    params: { query: { page: 1, pageSize: PAGE_SIZE } },
                }),
            ),
    });
    const review = useMutation({
        mutationFn: ({
            id,
            status,
        }: {
            id: string;
            status: "Actioned" | "Dismissed";
        }) =>
            unwrap(
                chatApi.POST("/api/v1/admin/chat/reports/{reportId}/review", {
                    params: { path: { reportId: id } },
                    body: { status },
                }),
            ),
        onSuccess: async () => {
            notice.ok("تم حفظ قرار البلاغ.");
            await queryClient.invalidateQueries({ queryKey: ["chat-reports"] });
        },
        onError: notice.fail,
    });
    return (
        <QueryState
            query={reports}
            isEmpty={(data) => data.items.length === 0}
            emptyTitle="لا توجد بلاغات على الشات"
            emptyDescription="كل البلاغات تمت مراجعتها أو لا توجد بلاغات حالياً."
            emptyIcon="check"
        >
            {(data) => (
                <div className="flex flex-col gap-3">
                    {data.items.map((report: any) => (
                        <article
                            key={report.id}
                            className={`${card} rounded-[16px] p-4 flex flex-col gap-3`}
                        >
                            <div className="flex flex-wrap items-center gap-2">
                                <Pill
                                    tone={
                                        report.status === "Open"
                                            ? "warn"
                                            : report.status === "Actioned"
                                              ? "bad"
                                              : "ok"
                                    }
                                >
                                    {report.status}
                                </Pill>
                                <span className={`text-xs ${muted}`}>
                                    {fmtDateTime(report.createdAtUtc)}
                                </span>
                                <span className={`text-xs ${muted} ms-auto`}>
                                    المبلّغ: <bdi>{report.reporterUserId}</bdi>
                                </span>
                            </div>
                            <p className="text-sm">{report.reason}</p>
                            {report.message && (
                                <div className="rounded-xl bg-[#F6F7FA] p-3 text-sm leading-7">
                                    {report.message.body}
                                </div>
                            )}
                            {report.status === "Open" && (
                                <div className="flex flex-wrap gap-2">
                                    <button
                                        type="button"
                                        className={btnDanger}
                                        disabled={review.isPending}
                                        onClick={() =>
                                            review.mutate({
                                                id: report.id,
                                                status: "Actioned",
                                            })
                                        }
                                    >
                                        حذف الرسالة واتخاذ إجراء
                                    </button>
                                    <button
                                        type="button"
                                        className={btnOutline}
                                        disabled={review.isPending}
                                        onClick={() =>
                                            review.mutate({
                                                id: report.id,
                                                status: "Dismissed",
                                            })
                                        }
                                    >
                                        رفض البلاغ
                                    </button>
                                </div>
                            )}
                        </article>
                    ))}
                </div>
            )}
        </QueryState>
    );
}

function Messages({ notice, teamId, teamName }: { notice: Notice; teamId?: string; teamName?: string }) {
    const queryClient = useQueryClient();
    const [page, setPage] = useState(1);
    const [scope, setScope] = useState<MessageScope>(teamId ? "teams" : "all");
    const messages = useQuery({
        queryKey: ["chat-messages", scope, page, teamId],
        queryFn: () =>
            unwrap<ChatPage<ChatMessage>>(
                chatApi.GET("/api/v1/admin/chat/messages", {
                    params: {
                        query: {
                            page,
                            pageSize: PAGE_SIZE,
                            teamId,
                            isGlobal:
                                scope === "all"
                                    ? undefined
                                    : scope === "global",
                        },
                    },
                }),
            ),
    });
    const remove = useMutation({
        mutationFn: (messageId: string) =>
            unwrap(
                chatApi.POST("/api/v1/admin/chat/messages/{messageId}/delete", {
                    params: { path: { messageId } },
                    body: { reason: "حذف من مراجعة الشات" },
                }),
            ),
        onSuccess: async () => {
            notice.ok("تم حذف الرسالة.");
            await queryClient.invalidateQueries({
                queryKey: ["chat-messages"],
            });
        },
        onError: notice.fail,
    });
    return (
        <div className="flex flex-col gap-3">
            {teamId && (
                <div className="rounded-2xl border border-[#F4D27A] bg-[#FFF8E7] px-4 py-3 text-sm flex flex-wrap items-center gap-2">
                    <span className="font-bold">رسائل فريق: {teamName || "فريق محدد"}</span>
                    <a href="/chat" className="ms-auto text-xs font-bold text-brand-red hover:underline">عرض كل الشات</a>
                </div>
            )}
            <Tabs<MessageScope>
                tabs={[
                    ["all", "كل الرسائل"],
                    ["global", "الشات العام"],
                    ["teams", "شات الفرق"],
                ]}
                value={scope}
                onChange={(value) => {
                    setScope(value);
                    setPage(1);
                }}
            />
            <QueryState
                query={messages}
                isEmpty={(data) => data.items.length === 0}
                emptyTitle="لا توجد رسائل محفوظة"
                emptyDescription="الرسائل الأقدم من ١٥ يوم يتم تنظيفها تلقائياً."
                emptyIcon="inbox"
            >
                {(data) => (
                    <div className={`${card} rounded-[16px] overflow-hidden`}>
                        <div className="divide-y divide-[#EEF0F5]">
                            {data.items.map((message: any) => (
                                <div
                                    key={message.id}
                                    className="p-4 flex flex-wrap items-start gap-3"
                                >
                                    <MessageCircle
                                        className="size-5 text-ink mt-1"
                                        aria-hidden="true"
                                    />
                                    <div className="flex-1 min-w-[240px]">
                                        <p className="text-sm leading-7 break-words">
                                            {message.body}
                                        </p>
                                        <div className="mt-2 flex flex-wrap items-center gap-2 text-xs">
                                            <span className={muted}>
                                                المرسل:{" "}
                                                <bdi className="font-semibold text-ink">
                                                    {message.senderName ||
                                                        "مستخدم غير معروف"}
                                                </bdi>
                                            </span>
                                            <span className="text-slate-300">
                                                ·
                                            </span>
                                            <Pill
                                                tone={
                                                    message.isGlobal
                                                        ? "navy"
                                                        : "neutral"
                                                }
                                            >
                                                {message.isGlobal
                                                    ? "الشات العام"
                                                    : `فريق: ${message.teamName || "غير معروف"}`}
                                            </Pill>
                                            <span className={muted}>
                                                ·{" "}
                                                {fmtDateTime(
                                                    message.createdAtUtc,
                                                )}
                                            </span>
                                        </div>
                                    </div>
                                    {message.status !== "Deleted" && (
                                        <button
                                            type="button"
                                            className={btnSmall}
                                            disabled={remove.isPending}
                                            onClick={() =>
                                                remove.mutate(message.id)
                                            }
                                        >
                                            <Trash2 className="size-4" /> حذف
                                        </button>
                                    )}
                                </div>
                            ))}
                        </div>
                        <div className="p-3">
                            <Pager
                                page={data.page}
                                pageSize={data.pageSize}
                                total={data.totalCount}
                                onChange={setPage}
                            />
                        </div>
                    </div>
                )}
            </QueryState>
        </div>
    );
}

function Bans({ notice }: { notice: Notice }) {
    const queryClient = useQueryClient();
    const [userSearch, setUserSearch] = useState("");
    const [selectedUser, setSelectedUser] = useState<UserOption | null>(null);
    const [isUserMenuOpen, setIsUserMenuOpen] = useState(false);
    const [reason, setReason] = useState("");
    const users = useQuery({
        queryKey: ["admin-chat-ban-users", userSearch],
        enabled: userSearch.trim().length >= 2,
        queryFn: () =>
            unwrap<{ items: UserOption[] }>(
                chatApi.GET("/api/v1/admin/users", {
                    params: {
                        query: { q: userSearch.trim(), page: 1, pageSize: 20 },
                    },
                }),
            ),
    });
    const bans = useQuery({
        queryKey: ["chat-bans"],
        queryFn: () =>
            unwrap<ChatPage<ChatBan>>(
                chatApi.GET("/api/v1/admin/chat/bans", {
                    params: { query: { page: 1, pageSize: PAGE_SIZE } },
                }),
            ),
    });
    const ban = useMutation({
        mutationFn: () =>
            unwrap(
                chatApi.POST("/api/v1/admin/chat/bans", {
                    body: {
                        userId: selectedUser!.id,
                        roomId: null,
                        reason: reason.trim(),
                        expiresAtUtc: null,
                    },
                }),
            ),
        onSuccess: async () => {
            setUserSearch("");
            setSelectedUser(null);
            setReason("");
            notice.ok("تم حظر المستخدم من كل المحادثات.");
            await queryClient.invalidateQueries({ queryKey: ["chat-bans"] });
        },
        onError: notice.fail,
    });
    const unban = useMutation({
        mutationFn: (banId: string) =>
            unwrap(
                chatApi.DELETE("/api/v1/admin/chat/bans/{banId}", {
                    params: { path: { banId } },
                }),
            ),
        onSuccess: async () => {
            notice.ok("تم فك الحظر.");
            await queryClient.invalidateQueries({ queryKey: ["chat-bans"] });
        },
        onError: notice.fail,
    });
    return (
        <div className="flex flex-col gap-4">
            <div
                className={`${card} rounded-[16px] p-4 flex flex-wrap gap-3 items-end`}
            >
                <div className="relative flex-1 min-w-[260px]">
                    <label
                        className="text-sm font-semibold"
                        htmlFor="chat-ban-user-search"
                    >
                        المستخدم
                    </label>
                    <div className="relative mt-1">
                        <Search
                            className="pointer-events-none absolute start-3 top-1/2 size-4 -translate-y-1/2 text-slate-400"
                            aria-hidden="true"
                        />
                        <input
                            id="chat-ban-user-search"
                            className={`${inputClass} ps-9 pe-9`}
                            value={
                                selectedUser
                                    ? `${selectedUser.fullName} (${selectedUser.maskedPhone || selectedUser.email || ""})`
                                    : userSearch
                            }
                            onChange={(event) => {
                                setSelectedUser(null);
                                setUserSearch(event.target.value);
                                setIsUserMenuOpen(true);
                            }}
                            onFocus={() => setIsUserMenuOpen(true)}
                            placeholder="ابحث باسم المستخدم أو رقمه أو إيميله"
                            autoComplete="off"
                            readOnly={!!selectedUser}
                        />
                        {selectedUser ? (
                            <button
                                type="button"
                                className="absolute end-3 top-1/2 -translate-y-1/2 text-slate-400 hover:text-slate-700"
                                onClick={() => {
                                    setSelectedUser(null);
                                    setUserSearch("");
                                    setIsUserMenuOpen(true);
                                }}
                                aria-label="تغيير المستخدم"
                            >
                                <X className="size-4" />
                            </button>
                        ) : (
                            <ChevronDown
                                className="pointer-events-none absolute end-3 top-1/2 size-4 -translate-y-1/2 text-slate-400"
                                aria-hidden="true"
                            />
                        )}
                    </div>
                    {isUserMenuOpen &&
                        !selectedUser &&
                        userSearch.trim().length >= 2 && (
                            <div
                                className="absolute inset-x-0 top-full z-20 mt-2 max-h-64 overflow-auto rounded-xl border border-[#DCE1EA] bg-white p-1 shadow-lg"
                                role="listbox"
                            >
                                {users.isLoading && (
                                    <p className={`px-3 py-3 text-sm ${muted}`}>
                                        جاري البحث...
                                    </p>
                                )}
                                {!users.isLoading &&
                                    ((users.data?.items ?? []) as UserOption[])
                                        .length === 0 && (
                                        <p
                                            className={`px-3 py-3 text-sm ${muted}`}
                                        >
                                            لا يوجد مستخدمون مطابقون
                                        </p>
                                    )}
                                {(
                                    (users.data?.items ?? []) as UserOption[]
                                ).map((user) => (
                                    <button
                                        key={user.id}
                                        type="button"
                                        className="flex w-full items-center gap-3 rounded-lg px-3 py-2 text-start hover:bg-slate-50"
                                        onMouseDown={(event) =>
                                            event.preventDefault()
                                        }
                                        onClick={() => {
                                            setSelectedUser(user);
                                            setUserSearch("");
                                            setIsUserMenuOpen(false);
                                        }}
                                        role="option"
                                    >
                                        <span className="flex size-8 shrink-0 items-center justify-center rounded-full bg-slate-100 text-ink">
                                            <Check className="size-4 opacity-0" />
                                        </span>
                                        <span className="min-w-0 flex-1">
                                            <bdi className="block truncate text-sm font-semibold">
                                                {user.fullName}
                                            </bdi>
                                            <bdi
                                                className={`block truncate text-xs ${muted}`}
                                            >
                                                {user.maskedPhone ||
                                                    user.email ||
                                                    user.id}
                                            </bdi>
                                        </span>
                                    </button>
                                ))}
                            </div>
                        )}
                </div>
                <label className="flex-[2] min-w-[260px] text-sm font-semibold">
                    سبب الحظر
                    <input
                        className={`${inputClass} mt-1`}
                        value={reason}
                        onChange={(event) => setReason(event.target.value)}
                        placeholder="سبب واضح للحظر"
                    />
                </label>
                <button
                    type="button"
                    className={btnPrimary}
                    disabled={
                        !selectedUser ||
                        reason.trim().length < 5 ||
                        ban.isPending
                    }
                    onClick={() => ban.mutate()}
                >
                    <ShieldBan className="size-4" /> حظر من كل الشات
                </button>
            </div>
            <QueryState
                query={bans}
                isEmpty={(data) => data.items.length === 0}
                emptyTitle="لا يوجد مستخدمون محظورون"
                emptyDescription="قائمة الحظر العامة فارغة حالياً."
                emptyIcon="check"
            >
                {(data) => (
                    <div
                        className={`${card} rounded-[16px] divide-y divide-[#EEF0F5]`}
                    >
                        {data.items.map((item: any) => (
                            <div
                                key={item.id}
                                className="p-4 flex flex-wrap gap-3 items-center"
                            >
                                <ShieldBan className="size-5 text-brand-red" />
                                <div className="flex-1 min-w-[240px]">
                                    <bdi>{item.userId}</bdi>
                                    <p className={`text-xs ${muted} mt-1`}>
                                        {item.reason} ·{" "}
                                        {fmtDateTime(item.createdAtUtc)}
                                    </p>
                                </div>
                                <button
                                    type="button"
                                    className={btnOutline}
                                    disabled={unban.isPending}
                                    onClick={() => unban.mutate(item.id)}
                                >
                                    فك الحظر
                                </button>
                            </div>
                        ))}
                    </div>
                )}
            </QueryState>
        </div>
    );
}
