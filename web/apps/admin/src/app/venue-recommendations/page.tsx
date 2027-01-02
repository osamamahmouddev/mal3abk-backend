"use client";

import React, { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import type { Schemas } from "@malabak/api-client";
import { ArrowUpRight, MapPin, Phone, UserRound } from "lucide-react";
import { Page, PageHeader, Pill, ReasonModal, type ReasonRequest, btnOutline, btnSmall, card, muted, toArabicDigits } from "@/components/ui";
import { Field, Pager, QueryState, Select, Table, fmtDateTime, useNotice } from "@/components/admin";
import { api, unwrap } from "@/lib/api";

type Recommendation = Schemas["VenueRecommendationItem"];
type Status = Recommendation["status"];
const PAGE_SIZE = 30;

const STATUS: Record<string, { label: string; tone: "ok" | "warn" | "bad" | "neutral" | "navy" }> = {
  New: { label: "جديد", tone: "warn" },
  Contacted: { label: "تم التواصل", tone: "navy" },
  AddedToPlatform: { label: "اتضاف للمنصة", tone: "ok" },
  NotInterested: { label: "مش مناسب حالياً", tone: "neutral" },
};

const STATUS_OPTIONS: [string, string][] = [
  ["", "كل الترشيحات"],
  ["New", "جديدة"],
  ["Contacted", "تم التواصل معاها"],
  ["AddedToPlatform", "اتضافت للمنصة"],
  ["NotInterested", "مش مناسبة حالياً"],
];

export default function VenueRecommendationsPage() {
  const client = useQueryClient();
  const notice = useNotice();
  const [status, setStatus] = useState("");
  const [page, setPage] = useState(1);
  const [draftStatuses, setDraftStatuses] = useState<Record<string, string>>({});
  const [reason, setReason] = useState<ReasonRequest | null>(null);
  const recommendations = useQuery({
    queryKey: ["venue-recommendations", status, page],
    queryFn: () => unwrap(api.GET("/api/v1/admin/venue-recommendations", {
      params: { query: { status: status || undefined, page, pageSize: PAGE_SIZE } },
    })),
  });

  const update = useMutation({
    mutationFn: ({ item, nextStatus, why }: { item: Recommendation; nextStatus: Status; why: string }) =>
      unwrap(api.PUT("/api/v1/admin/venue-recommendations/{id}/status", {
        params: { path: { id: item.id } },
        body: { status: nextStatus, reason: why },
      })),
    onSuccess: async () => {
      notice.ok("اتحدثت حالة الترشيح.");
      setDraftStatuses({});
      await client.invalidateQueries({ queryKey: ["venue-recommendations"] });
    },
    onError: notice.fail,
  });

  const requestStatusChange = (item: Recommendation) => {
    const nextStatus = (draftStatuses[item.id] ?? item.status) as Status;
    if (nextStatus === item.status) return;
    setReason({
      title: `تحديث حالة ترشيح ${item.venueName}`,
      body: `الحالة الجديدة: ${STATUS[nextStatus]?.label ?? "غير معروفة"}. اكتب ملاحظة قصيرة عشان تبقى واضحة للفريق.`,
      confirmLabel: "تأكيد التحديث",
      onConfirm: (why) => update.mutate({ item, nextStatus, why }),
    });
  };

  return (
    <Page>
      <PageHeader title="ترشيحات الملاعب" sub="الملاعب اللي الجمهور طلب مننا نضيفها. تواصل معاهم، وبعدها حدّث حالة كل ترشيح." count={recommendations.data?.totalCount} />
      {notice.node}

      <div className={`${card} rounded-2xl p-4`}>
        <div className="grid gap-3 sm:grid-cols-[minmax(240px,360px)_1fr] sm:items-end">
          <Field label="حالة الترشيح">
            <Select label="حالة الترشيح" value={status} options={STATUS_OPTIONS} onChange={(value) => { setStatus(value); setPage(1); }} />
          </Field>
          <p className={`text-xs leading-5 ${muted}`}>أرقام التواصل خاصة بفريق الإدارة. بيانات الموقع بتظهر لو صاحب الترشيح كتب عنوان أو شارك رابط الخريطة.</p>
        </div>
      </div>

      <QueryState
        query={recommendations}
        isEmpty={(data) => data.items.length === 0}
        emptyTitle={status ? "مفيش ترشيحات بالحالة دي" : "لسه مفيش ترشيحات ملاعب"}
        emptyDescription="لما حد يرشّح ملعب من صفحة التسجيل، بياناته هتظهر هنا عشان الفريق يتواصل معاه."
        emptyIcon="users"
      >
        {(data) => (
          <>
            <Table<Recommendation>
              caption="ترشيحات الملاعب"
              rows={data.items}
              rowKey={(item) => item.id}
              columns={[
                {
                  title: "الملعب والتواصل",
                  cell: (item) => (
                    <div className="flex min-w-[190px] flex-col gap-1">
                      <strong className="text-sm text-slate-900">{item.venueName}</strong>
                      {item.ownerName && <span className="inline-flex items-center gap-1 text-xs text-slate-500"><UserRound className="size-3" /> صاحب الملعب: {item.ownerName}</span>}
                      {item.phoneNumber ? (
                        <a href={`tel:${item.phoneNumber}`} dir="ltr" className="w-fit text-xs font-semibold text-navy-900 underline decoration-slate-300 underline-offset-2">{item.phoneNumber}</a>
                      ) : <span className="text-xs text-red-700">رقم التواصل غير متاح</span>}
                    </div>
                  ),
                },
                {
                  title: "المكان",
                  cell: (item) => (
                    <div className="flex max-w-[260px] flex-col gap-1.5 text-xs text-slate-700">
                      {item.locationDescription && <span className="inline-flex items-start gap-1.5"><MapPin className="mt-0.5 size-3.5 shrink-0 text-slate-500" />{item.locationDescription}</span>}
                      {item.locationUrl && <a href={item.locationUrl} target="_blank" rel="noreferrer" className="inline-flex w-fit items-center gap-1 font-semibold text-navy-900 underline underline-offset-2"><ArrowUpRight className="size-3.5" />افتح المكان على الخريطة</a>}
                    </div>
                  ),
                },
                {
                  title: "وصلنا إمتى",
                  cell: (item) => <span className="whitespace-nowrap text-xs text-slate-600">{fmtDateTime(item.createdAtUtc)}</span>,
                },
                {
                  title: "الحالة والمتابعة",
                  cell: (item) => {
                    const current = draftStatuses[item.id] ?? item.status;
                    const statusMeta = STATUS[item.status] ?? { label: "حالة أخرى", tone: "neutral" as const };
                    return (
                      <div className="flex min-w-[210px] flex-col items-start gap-2">
                        <Pill tone={statusMeta.tone}>{statusMeta.label}</Pill>
                        <div className="flex items-center gap-1.5">
                          <Select label={`حالة ترشيح ${item.venueName}`} value={current} options={STATUS_OPTIONS.slice(1)} onChange={(value) => setDraftStatuses((all) => ({ ...all, [item.id]: value }))} className="!min-h-[36px] !px-2 !text-xs" />
                          <button type="button" className={btnSmall} disabled={current === item.status || update.isPending} onClick={() => requestStatusChange(item)}>تحديث</button>
                        </div>
                      </div>
                    );
                  },
                },
                {
                  title: "",
                  cell: (item) => item.phoneNumber ? <a href={`tel:${item.phoneNumber}`} className={btnOutline}><Phone className="size-4" />اتصال</a> : null,
                },
              ]}
            />
            <Pager page={page} pageSize={PAGE_SIZE} total={data.totalCount} onChange={setPage} />
          </>
        )}
      </QueryState>

      <ReasonModal request={reason} onClose={() => setReason(null)} />
    </Page>
  );
}
