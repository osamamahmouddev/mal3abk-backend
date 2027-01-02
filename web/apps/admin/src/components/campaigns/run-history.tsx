"use client";
import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { getMessages } from "@malabak/i18n";
import { api, unwrap } from "@/lib/api";
import { Pager, QueryState, fmtDateTime, num } from "@/components/admin";
import { card, muted, Pill } from "@/components/ui";
const t = getMessages("ar").campaigns;
export function CampaignRunHistory({ id }: { id: string }) {
    const [page, setPage] = useState(1);
    const query = useQuery({
        queryKey: ["campaign-runs", id, page],
        refetchInterval: 10000,
        queryFn: () =>
            unwrap(
                api.GET("/api/v1/admin/notification-campaigns/{id}/runs", {
                    params: { path: { id }, query: { page } },
                }),
            ),
    });
    return (
        <section className="space-y-3">
            <h2 className="font-bold">{t.runs}</h2>
            <QueryState
                query={query}
                isEmpty={(d) => !d.items?.length}
                empty={t.noRuns}
            >
                {(data) => (
                    <>
                        {data.items?.map((run) => (
                            <article
                                key={run.id}
                                className={`${card} rounded-[18px] space-y-3 p-4`}
                            >
                                <div className="flex flex-wrap items-center justify-between gap-2">
                                    <strong>{run.titleAr}</strong>
                                    <Pill
                                        tone={
                                            run.cancelled
                                                ? "warn"
                                                : run.fanoutComplete
                                                  ? "ok"
                                                  : "neutral"
                                        }
                                    >
                                        {run.cancelled
                                            ? t.stopped
                                            : run.fanoutComplete
                                              ? t.complete
                                              : t.processing}
                                    </Pill>
                                </div>
                                <p className="whitespace-pre-wrap text-sm">
                                    {run.bodyAr}
                                </p>
                                <p className={muted}>
                                    {fmtDateTime(run.createdAtUtc)} ·{" "}
                                    {run.manual ? t.manual : t.automatic}
                                </p>
                                <dl className="grid gap-3 text-sm sm:grid-cols-2">
                                    {[
                                        [t.queuedCount, run.queued],
                                        [t.skipped, run.skipped],
                                        [t.pushSent, run.pushSent],
                                        [t.pending, run.pushPending],
                                        [t.failed, run.pushFailed],
                                    ].map(([label, value]) => (
                                        <div
                                            key={String(label)}
                                            className="flex justify-between gap-2"
                                        >
                                            <dt className={muted}>{label}</dt>
                                            <dd className="font-semibold">
                                                {num(Number(value ?? 0))}
                                            </dd>
                                        </div>
                                    ))}
                                </dl>
                            </article>
                        ))}
                        <Pager
                            page={page}
                            pageSize={20}
                            total={data.totalCount ?? 0}
                            onChange={setPage}
                        />
                    </>
                )}
            </QueryState>
        </section>
    );
}
