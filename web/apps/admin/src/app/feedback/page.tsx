"use client";

import React, { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { MessageSquareText, Smartphone, Star } from "lucide-react";
import { KpiCard, Page, PageHeader, Tabs, card, muted, toArabicDigits } from "@/components/ui";
import { Pager, QueryState, fmtDateTime } from "@/components/admin";
import { api, unwrap } from "@/lib/api";
import { stars } from "@/lib/review-tags";

const PAGE_SIZE = 25;
type View = "messages" | "all";

/** What players think of the app: the in-app rating and, from unhappy ones, what to improve. */
export default function FeedbackPage() {
  const [view, setView] = useState<View>("messages");
  const [page, setPage] = useState(1);
  const feedback = useQuery({
    queryKey: ["admin-app-feedback", view, page],
    queryFn: () =>
      unwrap(api.GET("/api/v1/admin/app-feedback", { params: { query: { withMessage: view === "messages", page, pageSize: PAGE_SIZE } } })),
  });
  const s = feedback.data?.summary;

  return (
    <Page>
      <PageHeader title="آراء المستخدمين" sub="تقييم اللاعبين للتطبيق واقتراحاتهم. اللي بيدّي ٤ أو ٥ نجوم بنوديه يقيّم في المتجر، والباقي بيكتبلنا نحسّن إيه." count={feedback.data?.total} />
      <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
        <KpiCard label="متوسط التقييم" value={s?.average != null ? `${toArabicDigits(Number(s.average.toFixed(1)))} / ٥` : "—"} icon={<Star className="size-5" />} />
        <KpiCard label="عدد التقييمات" value={toArabicDigits(s?.count ?? 0)} icon={<Smartphone className="size-5" />} />
        <KpiCard label="اقتراحات مكتوبة" value={toArabicDigits(s?.withMessage ?? 0)} icon={<MessageSquareText className="size-5" />} />
      </div>
      {s && s.count > 0 && (
        <div className={`${card} rounded-2xl p-4 flex flex-col gap-1.5`}>
          {[5, 4, 3, 2, 1].map((n) => {
            const c = s.distribution[n - 1] ?? 0;
            return (
              <div key={n} className="flex items-center gap-2 text-[13px]">
                <span className="w-16 text-amber-500 tracking-wider">{stars(n).slice(0, n)}</span>
                <div className="flex-1 h-2 rounded-full bg-slate-100 overflow-hidden">
                  <div className="h-full bg-amber-400" style={{ width: `${(c / s.count) * 100}%` }} />
                </div>
                <span className={`w-10 text-end ${muted}`}>{toArabicDigits(c)}</span>
              </div>
            );
          })}
        </div>
      )}
      <Tabs<View>
        tabs={[
          ["messages", "الاقتراحات"],
          ["all", "كل التقييمات"],
        ]}
        value={view}
        onChange={(v) => {
          setView(v);
          setPage(1);
        }}
      />
      <QueryState
        query={feedback}
        isEmpty={(d) => d.total === 0}
        emptyTitle={view === "messages" ? "لسه مفيش اقتراحات" : "لسه مفيش تقييمات"}
        emptyDescription="بتيجي من الرسالة اللي بتظهر للاعبين جوه التطبيق، أو من الإعدادات."
        emptyIcon="inbox"
      >
        {(d) => (
          <div className="flex flex-col gap-2">
            {d.items.map((f) => (
              <article key={f.id} className={`${card} rounded-2xl p-4 flex flex-col gap-1.5`}>
                <header className="flex flex-wrap items-center justify-between gap-2">
                  <strong className="text-[14px] text-slate-900">{f.userName}</strong>
                  <span className="text-amber-500 tracking-wider" aria-label={`${f.rating} من ٥`}>
                    {stars(f.rating)}
                  </span>
                </header>
                {f.message && <p className="text-[14px] text-slate-800 whitespace-pre-wrap">{f.message}</p>}
                <span className={`text-[12px] ${muted}`}>
                  {f.platform === "ios" ? "iPhone" : f.platform === "android" ? "Android" : f.platform} {f.appVersion ? `· ${f.appVersion}` : ""} · {fmtDateTime(f.createdAtUtc)}
                </span>
              </article>
            ))}
            <Pager page={d.page} pageSize={d.pageSize} total={d.total} onChange={setPage} />
          </div>
        )}
      </QueryState>
    </Page>
  );
}
