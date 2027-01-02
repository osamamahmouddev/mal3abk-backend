"use client";
import { useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { getMessages } from "@malabak/i18n";
import { ApiError, api, unwrap } from "@/lib/api";
import { Pager, QueryState, fmtDateTime, useNotice } from "@/components/admin";
import {
    Page,
    Pill,
    btnPrimary,
    btnOutline,
    btnDanger,
    card,
    muted,
} from "@/components/ui";
import { CampaignForm } from "@/components/campaigns/campaign-form";
import { MessageForm } from "@/components/campaigns/message-form";
import { CampaignConfirmation } from "@/components/campaigns/confirmation";
import { CampaignRunHistory } from "@/components/campaigns/run-history";
import { BellRing, CalendarClock, MessageSquareText } from "lucide-react";
const t = getMessages("ar").campaigns;
type Operation = {
    request: () => Promise<unknown>;
    success?: string;
    after?: () => void;
};
export default function NotificationCampaignsPage() {
    const [page, setPage] = useState(1);
    const [selected, setSelected] = useState<string | null>(null);
    const [editingMessage, setEditingMessage] = useState<string | null>(null);
    const [confirm, setConfirm] = useState<{
        title: string;
        body: string;
        execute: () => void;
    } | null>(null);
    const sendRequests = useRef<Record<string, string>>({});
    const cache = useQueryClient();
    const notice = useNotice();
    const list = useQuery({
        queryKey: ["notification-campaigns", page],
        queryFn: () =>
            unwrap(
                api.GET("/api/v1/admin/notification-campaigns", {
                    params: { query: { page } },
                }),
            ),
    });
    const campaign = list.data?.items?.find((c) => c.id === selected);
    const campaigns = list.data?.items ?? [];
    const activeCount = campaigns.filter((item) => item.enabled).length;
    const messageCount = campaigns.reduce((sum, item) => sum + (item.messages?.length ?? 0), 0);
    const action = useMutation({
        mutationFn: (op: Operation) => op.request(),
        onSuccess: async (_, op) => {
            notice.ok(op.success ?? t.saved);
            op.after?.();
            await Promise.all([
                cache.invalidateQueries({
                    queryKey: ["notification-campaigns"],
                }),
                cache.invalidateQueries({ queryKey: ["campaign-runs"] }),
            ]);
        },
        onError: async (error) => {
            notice.fail(
                error instanceof ApiError && error.code && t.errors[error.code]
                    ? new Error(t.errors[error.code])
                    : error,
            );
            await cache.invalidateQueries({
                queryKey: ["notification-campaigns"],
            });
        },
    });
    return (
        <Page>
            <section className="relative isolate overflow-hidden rounded-[26px] bg-[#0F1B3D] px-5 py-6 text-white shadow-[0_18px_42px_-28px_rgba(15,27,61,0.7)] sm:px-7 sm:py-7">
                <div aria-hidden="true" className="absolute -left-12 -top-20 -z-10 size-56 rounded-full bg-[#D63B2F]/25 blur-3xl" />
                <div className="flex flex-col gap-5 sm:flex-row sm:items-center sm:justify-between">
                    <div className="flex items-start gap-4">
                        <span className="grid size-12 shrink-0 place-items-center rounded-2xl border border-white/10 bg-white/[0.08]"><BellRing className="size-5" /></span>
                        <div><span className="text-xs font-semibold text-white/60">إدارة التواصل مع اللاعبين</span><h1 className="mt-1 text-2xl font-extrabold tracking-tight sm:text-[30px]">{t.title}</h1><p className="mt-1 max-w-2xl text-sm leading-6 text-white/65">{t.subtitle}</p></div>
                    </div>
                    <button className={btnPrimary} onClick={() => { setSelected(null); setEditingMessage(null); }}>
                        {t.new}
                    </button>
                </div>
            </section>
            {notice.node}
            <section className="grid gap-3 sm:grid-cols-3" aria-label="ملخص الإشعارات الدورية">
                <div className={`${card} rounded-2xl p-4 flex items-center gap-3`}>
                    <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-[#E8EEF9] text-[#0F1B3D]"><BellRing className="size-5" /></span>
                    <span><span className={`block text-xs ${muted}`}>الحملات في الصفحة</span><strong className="mt-0.5 block text-xl tabular-nums">{list.isLoading ? "—" : campaigns.length}</strong></span>
                </div>
                <div className={`${card} rounded-2xl p-4 flex items-center gap-3`}>
                    <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-[#E5F5EB] text-[#1B6E3E]"><CalendarClock className="size-5" /></span>
                    <span><span className={`block text-xs ${muted}`}>حملات مفعّلة</span><strong className="mt-0.5 block text-xl tabular-nums">{list.isLoading ? "—" : activeCount}</strong></span>
                </div>
                <div className={`${card} rounded-2xl p-4 flex items-center gap-3`}>
                    <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-[#FEF3D6] text-[#7A4D00]"><MessageSquareText className="size-5" /></span>
                    <span><span className={`block text-xs ${muted}`}>رسائل معرفة</span><strong className="mt-0.5 block text-xl tabular-nums">{list.isLoading ? "—" : messageCount}</strong></span>
                </div>
            </section>
            <section className="rounded-2xl border border-[#D8E0EC] bg-[#F8FAFD] px-4 py-3.5 sm:px-5">
                <p className="text-sm font-semibold text-ink">{t.consent}</p>
                <div className="mt-1.5 flex flex-col gap-1 sm:flex-row sm:gap-5">
                    <p className={`text-xs leading-6 ${muted}`}>{t.rotation}</p>
                    <p className={`text-xs leading-6 ${muted}`}>{t.editNotice}</p>
                </div>
            </section>
            <div className="grid items-start gap-5 xl:grid-cols-[minmax(280px,340px)_minmax(0,1fr)]">
                <section className="space-y-3">
                    <QueryState
                        query={list}
                        isEmpty={(d) => !d.items?.length}
                        empty={t.empty}
                    >
                        {(data) => (
                            <>
                                {data.items?.map((c) => (
                                    <button
                                        type="button"
                                        key={c.id}
                                        className={`${card} w-full rounded-2xl p-4 text-start focus-visible:outline-brand-red ${selected === c.id ? "border-[#0F1B3D] ring-2 ring-[#0F1B3D]/10" : "hover:border-[#BFC8D6] hover:shadow-[0_10px_24px_-18px_rgba(15,27,61,0.3)]"}`}
                                        aria-pressed={selected === c.id}
                                        onClick={() => {
                                            setSelected(c.id!);
                                            setEditingMessage(null);
                                        }}
                                    >
                                        <strong className="block">
                                            {c.name}
                                        </strong>
                                        <Pill
                                            tone={c.enabled ? "ok" : "neutral"}
                                        >
                                            {c.enabled ? t.active : t.paused}
                                        </Pill>
                                        <p className={`${muted} mt-2`}>
                                            {
                                                t.frequencies[
                                                    String(c.frequency ?? 0)
                                                ]
                                            }
                                        </p>
                                        <p className={muted}>
                                            {t.next}:{" "}
                                            {c.nextDueAtUtc
                                                ? fmtDateTime(c.nextDueAtUtc)
                                                : "—"}
                                        </p>
                                    </button>
                                ))}
                                <Pager
                                    page={page}
                                    pageSize={20}
                                    total={data.totalCount ?? 0}
                                    onChange={(p) => {
                                        setPage(p);
                                        setSelected(null);
                                    }}
                                />
                            </>
                        )}
                    </QueryState>
                    <button
                        type="button"
                        className={btnOutline}
                        onClick={() => list.refetch()}
                    >
                        {t.refresh}
                    </button>
                </section>
                <section className="space-y-5">
                    <CampaignForm
                        key={
                            campaign
                                ? `${campaign.id}:${campaign.version}`
                                : "new"
                        }
                        campaign={campaign}
                        busy={action.isPending}
                        onSave={(body) =>
                            action.mutate({
                                request: async () => {
                                    const result = campaign
                                        ? await unwrap(
                                              api.PUT(
                                                  "/api/v1/admin/notification-campaigns/{id}",
                                                  {
                                                      params: {
                                                          path: {
                                                              id: campaign.id!,
                                                          },
                                                      },
                                                      body,
                                                  },
                                              ),
                                          )
                                        : await unwrap(
                                              api.POST(
                                                  "/api/v1/admin/notification-campaigns",
                                                  { body },
                                              ),
                                          );
                                    setSelected(result.id!);
                                    return result;
                                },
                            })
                        }
                    />
                    {campaign && (
                        <>
                            <div className="flex flex-wrap gap-3">
                                <button
                                    type="button"
                                    className={btnOutline}
                                    disabled={action.isPending}
                                    onClick={() =>
                                        action.mutate({
                                            request: () =>
                                                unwrap(
                                                    api.POST(
                                                        "/api/v1/admin/notification-campaigns/{id}/pause",
                                                        {
                                                            params: {
                                                                path: {
                                                                    id: campaign.id!,
                                                                },
                                                            },
                                                            body: {
                                                                version:
                                                                    campaign.version,
                                                            },
                                                        },
                                                    ),
                                                ),
                                        })
                                    }
                                >
                                    {t.pause}
                                </button>
                                <button
                                    type="button"
                                    className={btnDanger}
                                    disabled={action.isPending}
                                    onClick={() =>
                                        setConfirm({
                                            title: t.deleteConfirm,
                                            body: campaign.name!,
                                            execute: () =>
                                                action.mutate({
                                                    request: () =>
                                                        unwrap(
                                                            api.DELETE(
                                                                "/api/v1/admin/notification-campaigns/{id}",
                                                                {
                                                                    params: {
                                                                        path: {
                                                                            id: campaign.id!,
                                                                        },
                                                                        query: {
                                                                            expectedVersion:
                                                                                campaign.version!,
                                                                        },
                                                                    },
                                                                },
                                                            ),
                                                        ),
                                                    after: () =>
                                                        setSelected(null),
                                                }),
                                        })
                                    }
                                >
                                    {t.delete}
                                </button>
                            </div>
                            <section className="space-y-3">
                                <h2 className="font-bold">{t.messages}</h2>
                                {!campaign.messages?.length && (
                                    <p className={muted}>{t.noMessages}</p>
                                )}
                                {campaign.messages?.map((m) => (
                                    <article
                                        key={m.id}
                                        className={`${card} rounded-[18px] space-y-3 p-4`}
                                    >
                                        <h3 className="font-bold">
                                            {m.titleAr}
                                        </h3>
                                        <p className="whitespace-pre-wrap text-sm leading-relaxed">
                                            {m.bodyAr}
                                        </p>
                                        <p className={muted}>
                                            {
                                                t.destinations[
                                                    String(m.destination ?? 0)
                                                ]
                                            }
                                        </p>
                                        <div className="flex flex-wrap gap-2">
                                            <button
                                                type="button"
                                                className={btnOutline}
                                                onClick={() =>
                                                    setEditingMessage(m.id!)
                                                }
                                            >
                                                {t.edit}
                                            </button>
                                            <button
                                                type="button"
                                                className={btnPrimary}
                                                disabled={action.isPending}
                                                onClick={() =>
                                                    setConfirm({
                                                        title: t.sendConfirm,
                                                        body: `${m.titleAr}\n\n${m.bodyAr}\n\n${t.sendBody}`,
                                                        execute: () => {
                                                            const key = `${campaign.id}:${m.id}`;
                                                            const requestId =
                                                                (sendRequests.current[
                                                                    key
                                                                ] ??=
                                                                    crypto.randomUUID());
                                                            action.mutate({
                                                                success:
                                                                    t.queued,
                                                                after: () => {
                                                                    delete sendRequests
                                                                        .current[
                                                                        key
                                                                    ];
                                                                },
                                                                request: () =>
                                                                    unwrap(
                                                                        api.POST(
                                                                            "/api/v1/admin/notification-campaigns/{id}/send-now",
                                                                            {
                                                                                params: {
                                                                                    path: {
                                                                                        id: campaign.id!,
                                                                                    },
                                                                                },
                                                                                body: {
                                                                                    version:
                                                                                        campaign.version,
                                                                                    requestId,
                                                                                    messageId:
                                                                                        m.id,
                                                                                },
                                                                            },
                                                                        ),
                                                                    ),
                                                            });
                                                        },
                                                    })
                                                }
                                            >
                                                {t.send}
                                            </button>
                                            <button
                                                type="button"
                                                className={btnDanger}
                                                disabled={action.isPending}
                                                onClick={() =>
                                                    setConfirm({
                                                        title: t.deleteConfirm,
                                                        body: m.titleAr!,
                                                        execute: () =>
                                                            action.mutate({
                                                                request: () =>
                                                                    unwrap(
                                                                        api.DELETE(
                                                                            "/api/v1/admin/notification-campaigns/{id}/messages/{messageId}",
                                                                            {
                                                                                params: {
                                                                                    path: {
                                                                                        id: campaign.id!,
                                                                                        messageId:
                                                                                            m.id!,
                                                                                    },
                                                                                    query: {
                                                                                        expectedVersion:
                                                                                            campaign.version!,
                                                                                    },
                                                                                },
                                                                            },
                                                                        ),
                                                                    ),
                                                                after: () =>
                                                                    setEditingMessage(
                                                                        null,
                                                                    ),
                                                            }),
                                                    })
                                                }
                                            >
                                                {t.delete}
                                            </button>
                                        </div>
                                    </article>
                                ))}
                                <button
                                    type="button"
                                    className={btnOutline}
                                    onClick={() => setEditingMessage(null)}
                                >
                                    {t.add}
                                </button>
                            </section>
                            <MessageForm
                                key={`${campaign.id}:${editingMessage}:${campaign.version}`}
                                message={campaign.messages?.find(
                                    (m) => m.id === editingMessage,
                                )}
                                version={campaign.version!}
                                busy={action.isPending}
                                onSave={(body) =>
                                    action.mutate({
                                        request: () =>
                                            editingMessage
                                                ? unwrap(
                                                      api.PUT(
                                                          "/api/v1/admin/notification-campaigns/{id}/messages/{messageId}",
                                                          {
                                                              params: {
                                                                  path: {
                                                                      id: campaign.id!,
                                                                      messageId:
                                                                          editingMessage,
                                                                  },
                                                              },
                                                              body,
                                                          },
                                                      ),
                                                  )
                                                : unwrap(
                                                      api.POST(
                                                          "/api/v1/admin/notification-campaigns/{id}/messages",
                                                          {
                                                              params: {
                                                                  path: {
                                                                      id: campaign.id!,
                                                                  },
                                                              },
                                                              body,
                                                          },
                                                      ),
                                                  ),
                                        after: () => setEditingMessage(null),
                                    })
                                }
                            />
                            <CampaignRunHistory
                                key={campaign.id}
                                id={campaign.id!}
                            />
                        </>
                    )}
                </section>
            </div>
            {confirm && (
                <CampaignConfirmation
                    title={confirm.title}
                    body={confirm.body}
                    onConfirm={confirm.execute}
                    onClose={() => setConfirm(null)}
                />
            )}
        </Page>
    );
}
