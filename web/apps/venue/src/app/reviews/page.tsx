"use client";

import React, { useState } from "react";
import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import type { Schemas } from "@malabak/api-client";
import { MessageSquareReply, Star } from "lucide-react";
import { Badge, Page, PageTitle, Skeleton, Toast, card, muted, primaryBtn, secondaryBtn, toArabicDigits } from "@/components/ui";
import { useVenue } from "@/components/Providers";
import { P } from "@/lib/permissions";
import { api, unwrap } from "@/lib/api";
import { cairoDay } from "@/lib/booking-format";

type Review = Schemas["PublicVenueReviewDto"];
const PAGE_SIZE = 20;

const TAGS: Record<string, { label: string; good: boolean }> = {
  good_surface: { label: "أرضية كويسة", good: true },
  good_lighting: { label: "إضاءة كويسة", good: true },
  clean: { label: "نضيف", good: true },
  friendly_staff: { label: "تعامل محترم", good: true },
  on_time: { label: "في المعاد", good: true },
  bad_surface: { label: "الأرضية وحشة", good: false },
  poor_lighting: { label: "الإضاءة ضعيفة", good: false },
  not_clean: { label: "مش نضيف", good: false },
  rude_staff: { label: "تعامل وحش", good: false },
  late_start: { label: "اتأخروا", good: false },
};
const stars = (n: number) => "★".repeat(n) + "☆".repeat(Math.max(0, 5 - n));

/** What players said after playing here, once the Malabak team published it, and the venue's public answers. */
export default function ReviewsPage() {
  const { venueId, can } = useVenue();
  const canReply = can(P.venueEdit);
  const [page, setPage] = useState(1);
  const [toast, setToast] = useState<string | null>(null);

  const reviews = useQuery({
    queryKey: ["venue-reviews", venueId, page],
    enabled: !!venueId,
    placeholderData: keepPreviousData,
    queryFn: () =>
      unwrap(api.GET("/api/v1/venue-manager/venues/{venueId}/reviews", { params: { path: { venueId: venueId! }, query: { page, pageSize: PAGE_SIZE } } })),
  });
  const d = reviews.data;
  const pages = d ? Math.max(1, Math.ceil(d.total / d.pageSize)) : 1;

  return (
    <Page>
      <div className="flex flex-col gap-1">
        <PageTitle>التقييمات</PageTitle>
        <p className={`text-sm ${muted}`}>
          تقييمات اللاعبين بعد ما لعبوا عندك. فريق ملعبك بيراجع كل تقييم قبل ما يظهر في صفحة الملعب، وتقدر ترد على أي تقييم منشور.
        </p>
      </div>

      {reviews.isLoading && <Skeleton className="h-40 rounded-2xl" />}
      {d && (
        <>
          <section className={`${card} rounded-2xl p-5 grid gap-4 sm:grid-cols-[auto_1fr] items-center`}>
            <div className="flex flex-col items-center gap-1 px-4">
              <strong className="text-[40px] leading-none font-extrabold text-slate-900">
                {d.summary.average != null ? toArabicDigits(Number(d.summary.average.toFixed(1))) : "—"}
              </strong>
              <span className="text-amber-500 tracking-wider">{stars(Math.round(d.summary.average ?? 0))}</span>
              <span className={`text-xs ${muted}`}>{toArabicDigits(d.summary.count)} تقييم منشور</span>
            </div>
            <div className="flex flex-col gap-1.5">
              {[5, 4, 3, 2, 1].map((n) => {
                const c = d.summary.distribution[n - 1] ?? 0;
                return (
                  <div key={n} className="flex items-center gap-2 text-[13px]">
                    <span className="w-6 text-end">{toArabicDigits(n)}</span>
                    <Star className="size-3.5 text-amber-500" />
                    <div className="flex-1 h-2 rounded-full bg-slate-100 overflow-hidden">
                      <div className="h-full bg-amber-400" style={{ width: d.summary.count ? `${(c / d.summary.count) * 100}%` : 0 }} />
                    </div>
                    <span className={`w-8 text-end ${muted}`}>{toArabicDigits(c)}</span>
                  </div>
                );
              })}
            </div>
          </section>

          {d.pendingCount > 0 && (
            <p className="text-[13px] font-semibold text-[#7A4D00] bg-[#FEF3D6] rounded-xl px-3 py-2">
              فيه {toArabicDigits(d.pendingCount)} تقييم جديد بيتراجع وهيظهر هنا أول ما يتنشر.
            </p>
          )}

          {d.items.length === 0 ? (
            <div className={`${card} rounded-2xl p-8 text-center flex flex-col gap-1`}>
              <strong className="text-slate-900">لسه مفيش تقييمات منشورة</strong>
              <span className={`text-sm ${muted}`}>بعد ما اللاعبين يلعبوا عندك، هيقدروا يقيّموا الملعب خلال ١٤ يوم.</span>
            </div>
          ) : (
            <div className="flex flex-col gap-3">
              {d.items.map((r) => (
                <ReviewItem key={r.id} review={r} venueId={venueId!} canReply={canReply} onSaved={setToast} />
              ))}
            </div>
          )}

          {pages > 1 && (
            <div className="flex items-center justify-center gap-2">
              <button type="button" className={secondaryBtn} disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>
                السابق
              </button>
              <span className={`text-sm ${muted}`}>
                {toArabicDigits(page)} / {toArabicDigits(pages)}
              </span>
              <button type="button" className={secondaryBtn} disabled={page >= pages} onClick={() => setPage((p) => p + 1)}>
                التالي
              </button>
            </div>
          )}
        </>
      )}
      {toast && <Toast message={toast} onClose={() => setToast(null)} />}
    </Page>
  );
}

function ReviewItem({ review: r, venueId, canReply, onSaved }: { review: Review; venueId: string; canReply: boolean; onSaved: (m: string) => void }) {
  const queryClient = useQueryClient();
  const [editing, setEditing] = useState(false);
  const [text, setText] = useState(r.ownerReply ?? "");
  const [error, setError] = useState<string | null>(null);

  const save = useMutation({
    mutationFn: () =>
      unwrap(
        api.POST("/api/v1/venue-manager/venues/{venueId}/reviews/{reviewId}/reply", {
          params: { path: { venueId, reviewId: r.id } },
          body: { reply: text.trim() || null },
        }),
      ),
    onSuccess: async () => {
      setEditing(false);
      setError(null);
      onSaved(text.trim() ? "ردك اتنشر تحت التقييم." : "الرد اتشال.");
      await queryClient.invalidateQueries({ queryKey: ["venue-reviews"] });
    },
    onError: () => setError("مقدرناش نحفظ الرد. جرّب تاني."),
  });

  return (
    <article className={`${card} rounded-2xl p-4 flex flex-col gap-2`}>
      <header className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex flex-col">
          <strong className="text-[15px] text-slate-900">{r.playerName}</strong>
          <span className={`text-xs ${muted}`}>لعب {cairoDay(r.playedAtUtc)}</span>
        </div>
        <span className="text-[18px] tracking-wider text-amber-500" aria-label={`${r.rating} من ٥`}>
          {stars(r.rating)}
        </span>
      </header>
      {r.tags.length > 0 && (
        <div className="flex flex-wrap gap-1.5">
          {r.tags.map((t) => (
            <Badge key={t} tone={TAGS[t]?.good ? "ok" : "bad"}>
              {TAGS[t]?.label ?? t}
            </Badge>
          ))}
        </div>
      )}
      {r.comment && <p className="text-[14px] text-slate-800 whitespace-pre-wrap">{r.comment}</p>}

      {editing ? (
        <div className="flex flex-col gap-2">
          <textarea
            aria-label="ردك"
            className="w-full min-h-[84px] rounded-xl border border-[#DCE0E8] p-3 text-sm focus:outline-none focus:ring-2 focus:ring-brand-red/30"
            maxLength={500}
            value={text}
            onChange={(e) => setText(e.target.value)}
            placeholder="مثلاً: شكرًا على رأيك، غيّرنا الإضاءة الأسبوع ده."
          />
          {error && <span className="text-xs text-[#A8261C]">{error}</span>}
          <div className="flex gap-2">
            <button type="button" className={primaryBtn} disabled={save.isPending} onClick={() => save.mutate()}>
              {save.isPending ? "جاري…" : "نشر الرد"}
            </button>
            <button type="button" className={secondaryBtn} onClick={() => setEditing(false)}>
              إلغاء
            </button>
          </div>
        </div>
      ) : (
        <>
          {r.ownerReply && (
            <p className="text-[13px] text-slate-700 bg-slate-50 rounded-xl px-3 py-2">
              <strong>ردك: </strong>
              {r.ownerReply}
            </p>
          )}
          {canReply && (
            <button type="button" className={`${secondaryBtn} self-start`} onClick={() => setEditing(true)}>
              <MessageSquareReply className="size-4" />
              {r.ownerReply ? "تعديل الرد" : "رد على التقييم"}
            </button>
          )}
        </>
      )}
    </article>
  );
}
