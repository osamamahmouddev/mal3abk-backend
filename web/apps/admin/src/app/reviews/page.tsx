"use client";

import React, { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import type { Schemas } from "@malabak/api-client";
import { Check, MessageSquareQuote, X } from "lucide-react";
import { Page, PageHeader, Pill, ReasonModal, type ReasonRequest, Tabs, btnOutline, btnPrimary, card, muted, toArabicDigits } from "@/components/ui";
import { Pager, QueryState, fmtDate, fmtDateTime, useNotice } from "@/components/admin";
import { api, unwrap } from "@/lib/api";
import { REVIEW_TAGS, stars } from "@/lib/review-tags";

type Review = Schemas["AdminVenueReviewDto"];
type Status = "Pending" | "Published" | "Rejected";
const STATUS_VALUE: Record<Status, Schemas["VenueReviewStatus"]> = { Pending: 0, Published: 1, Rejected: 2 };
const PAGE_SIZE = 20;

/**
 * Players' venue reviews wait here before anyone sees them. Publish what is about the venue, even when it is harsh;
 * reject only abuse, personal details or what is not about the venue, with the reason kept in the audit log.
 */
export default function ReviewsPage() {
  const queryClient = useQueryClient();
  const notice = useNotice();
  const [status, setStatus] = useState<Status>("Pending");
  const [page, setPage] = useState(1);
  const [reason, setReason] = useState<ReasonRequest | null>(null);

  const reviews = useQuery({
    queryKey: ["admin-reviews", status, page],
    queryFn: () => unwrap(api.GET("/api/v1/admin/reviews", { params: { query: { status: STATUS_VALUE[status], page, pageSize: PAGE_SIZE } } })),
  });

  const refresh = () => queryClient.invalidateQueries({ queryKey: ["admin-reviews"] });
  const publish = useMutation({
    mutationFn: (id: string) => unwrap(api.POST("/api/v1/admin/reviews/{reviewId}/publish", { params: { path: { reviewId: id } } })),
    onSuccess: async () => {
      notice.ok("التقييم اتنشر وبقى ظاهر في صفحة الملعب.");
      await refresh();
    },
    onError: notice.fail,
  });
  const reject = useMutation({
    mutationFn: ({ id, why }: { id: string; why: string }) =>
      unwrap(api.POST("/api/v1/admin/reviews/{reviewId}/reject", { params: { path: { reviewId: id } }, body: { reason: why } })),
    onSuccess: async () => {
      notice.ok("التقييم اترفض ومش هيظهر.");
      await refresh();
    },
    onError: notice.fail,
  });

  const pending = reviews.data?.pendingCount ?? 0;

  return (
    <Page>
      <PageHeader
        title="تقييمات الملاعب"
        sub="التقييمات مش بتظهر غير لما تتنشر من هنا. انشر أي تقييم عن الملعب حتى لو سلبي، وارفض بس الشتايم أو البيانات الشخصية أو الكلام اللي ملوش علاقة بالملعب."
      />
      {notice.node}
      <Tabs<Status>
        tabs={[
          ["Pending", pending > 0 ? `مستني مراجعة (${toArabicDigits(pending)})` : "مستني مراجعة"],
          ["Published", "منشور"],
          ["Rejected", "مرفوض"],
        ]}
        value={status}
        onChange={(v) => {
          setStatus(v);
          setPage(1);
        }}
      />
      <QueryState
        query={reviews}
        isEmpty={(d) => d.total === 0}
        emptyTitle={status === "Pending" ? "مفيش تقييمات مستنية" : status === "Published" ? "لسه مفيش تقييمات منشورة" : "مفيش تقييمات مرفوضة"}
        emptyDescription="التقييمات بتيجي من اللاعبين بعد ما يلعبوا في الملعب."
        emptyIcon="inbox"
      >
        {(d) => (
          <div className="flex flex-col gap-3">
            {d.items.map((r) => (
              <ReviewCard
                key={r.id}
                review={r}
                busy={publish.isPending || reject.isPending}
                onPublish={status !== "Published" ? () => publish.mutate(r.id) : undefined}
                onReject={
                  status !== "Rejected"
                    ? () =>
                        setReason({
                          title: "رفض التقييم",
                          body: `تقييم ${r.playerName} لـ ${r.venueName} مش هيظهر لحد. اكتب السبب (بيتسجل في سجل التدقيق).`,
                          confirmLabel: "رفض",
                          onConfirm: (why) => reject.mutate({ id: r.id, why }),
                        })
                    : undefined
                }
              />
            ))}
            <Pager page={d.page} pageSize={d.pageSize} total={d.total} onChange={setPage} />
          </div>
        )}
      </QueryState>
      <ReasonModal request={reason} onClose={() => setReason(null)} />
    </Page>
  );
}

function ReviewCard({ review: r, busy, onPublish, onReject }: { review: Review; busy: boolean; onPublish?: () => void; onReject?: () => void }) {
  return (
    <article className={`${card} rounded-2xl p-4 flex flex-col gap-2`}>
      <header className="flex flex-wrap items-start justify-between gap-2">
        <div className="flex flex-col">
          <strong className="text-[15px] text-slate-900">{r.venueName}</strong>
          <span className={`text-[12px] ${muted}`}>
            {r.playerName} · لعب {fmtDate(r.playedAtUtc)} · قيّم {fmtDateTime(r.createdAtUtc)}
          </span>
        </div>
        <span className="text-[18px] tracking-wider text-amber-500" aria-label={`${r.rating} من ٥`}>
          {stars(r.rating)}
        </span>
      </header>
      {r.tags.length > 0 && (
        <div className="flex flex-wrap gap-1.5">
          {r.tags.map((t) => (
            <Pill key={t} tone={REVIEW_TAGS[t]?.good ? "ok" : "bad"}>
              {REVIEW_TAGS[t]?.label ?? t}
            </Pill>
          ))}
        </div>
      )}
      {r.comment ? <p className="text-[14px] text-slate-800 whitespace-pre-wrap">{r.comment}</p> : <p className={`text-[13px] ${muted}`}>من غير تعليق</p>}
      {r.ownerReply && (
        <p className="text-[13px] text-slate-700 bg-slate-50 rounded-xl px-3 py-2 flex gap-2">
          <MessageSquareQuote className="size-4 shrink-0 mt-0.5" />
          رد الملعب: {r.ownerReply}
        </p>
      )}
      {r.status === "Rejected" && r.rejectionReason && <Pill tone="bad">سبب الرفض: {r.rejectionReason}</Pill>}
      {(onPublish || onReject) && (
        <div className="flex flex-wrap gap-2 pt-1">
          {onPublish && (
            <button type="button" className={btnPrimary} disabled={busy} onClick={onPublish}>
              <Check className="size-4" />
              نشر
            </button>
          )}
          {onReject && (
            <button type="button" className={btnOutline} disabled={busy} onClick={onReject}>
              <X className="size-4" />
              رفض
            </button>
          )}
        </div>
      )}
    </article>
  );
}
