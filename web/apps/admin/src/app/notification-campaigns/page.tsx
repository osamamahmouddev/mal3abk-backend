"use client";
import { useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { getMessages } from "@malabak/i18n";
import { ApiError, api, unwrap } from "@/lib/api";
import { Pager, QueryState, fmtDateTime, useNotice } from "@/components/admin";
import {
    Page,
    PageHeader,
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
            <PageHeader
                title={t.title}
                sub={t.subtitle}
                children={
                    <button
                        className={btnPrimary}
                        onClick={() => {
                            setSelected(null);
                            setEditingMessage(null);
                        }}
                    >
                        {t.new}
                    </button>
                }
            />
            {notice.node}
            <section className={`${card} rounded-[18px] space-y-2 p-4`}>
                <p className="text-sm">{t.consent}</p>
                <p className={muted}>{t.rotation}</p>
                <p className={muted}>{t.editNotice}</p>
            </section>
            <div className="grid items-start gap-5 lg:grid-cols-[300px_1fr]">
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
                                        className={`${card} w-full rounded-[18px] p-4 text-start focus-visible:outline-brand-red`}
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
