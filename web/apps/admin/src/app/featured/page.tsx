"use client";

import React, { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import type { Schemas } from "@malabak/api-client";
import { Page, PageHeader, Pill, btnPrimary, btnSmall, card, muted } from "@/components/ui";
import { Field, QueryState, Select, Table, TextInput, fmtDateTime, num, useNotice } from "@/components/admin";
import { api, unwrap } from "@/lib/api";
import { BASE_PATH } from "@/lib/base-path";
import { TriangleAlert } from "lucide-react";

type Row = Schemas["FeaturedPlacementDto"];
const SLOTS: [string, string][] = [
  ["Home", "الصفحة الرئيسية"],
  ["Explore", "أعلى الاستكشاف"],
];
const DESTINATIONS: [string, string][] = [
  ["Venue", "ملعب"],
  ["Teams", "الفرق والتحديات"],
];

function localInput(offsetDays: number) {
  const d = new Date(Date.now() + offsetDays * 86_400_000);
  d.setMinutes(d.getMinutes() - d.getTimezoneOffset());
  return d.toISOString().slice(0, 16);
}

export default function FeaturedPage() {
  const queryClient = useQueryClient();
  const notice = useNotice();
  const [history, setHistory] = useState(false);
  const [venueId, setVenueId] = useState("");
  const [imageUrl, setImageUrl] = useState("");
  const [imageFile, setImageFile] = useState<File | null>(null);
  const [imagePreview, setImagePreview] = useState("");
  const [destinationType, setDestinationType] = useState("Venue");
  const [slot, setSlot] = useState("Explore");
  const [title, setTitle] = useState("");
  const [starts, setStarts] = useState(localInput(0));
  const [ends, setEnds] = useState(localInput(7));
  const [sort, setSort] = useState("0");

  const flags = useQuery({
    queryKey: ["feature-flags"],
    queryFn: () => unwrap(api.GET("/api/v1/admin/feature-flags")),
  });

  const toggleFlag = useMutation({
    mutationFn: ({ key, enabled }: { key: string; enabled: boolean }) =>
      unwrap(
        api.PUT("/api/v1/admin/feature-flags/{key}", {
          params: { path: { key } },
          body: { enabled, reason: "تعديل من شاشة الملاعب المميزة" },
        }),
      ),
    onSuccess: async (_, vars) => {
      notice.ok(`تم ${vars.enabled ? "تفعيل" : "إيقاف"} ميزة ${vars.key === "venues.featured" ? "الاستكشاف" : "الرئيسية"}.`);
      await queryClient.invalidateQueries({ queryKey: ["feature-flags"] });
    },
    onError: notice.fail,
  });

  const venuesQuery = useQuery({
    queryKey: ["admin-venues-select"],
    queryFn: () =>
      unwrap(
        api.GET("/api/v1/admin/venues", {
          params: { query: { approvalStatus: "Approved", pageSize: 100 } },
        }),
      ),
  });

  const placements = useQuery({
    queryKey: ["featured", history],
    queryFn: () =>
      unwrap(
        api.GET("/api/v1/admin/featured-venues", {
          params: { query: { includeEnded: history } },
        }),
      ),
  });

  const selectedVenue = (venuesQuery.data?.items ?? []).find((v) => v.id === venueId);

  const venueOptions: [string, string][] = [
    ["", "— اختر الملعب —"],
    ...((venuesQuery.data?.items ?? []).map((v) => [
      v.id,
      v.isPublished ? `${v.name} (منشور)` : `${v.name} (غير منشور)`,
    ] as [string, string])),
  ];

  const refresh = () => queryClient.invalidateQueries({ queryKey: ["featured"] });

  const create = useMutation({
    mutationFn: async () => {
      let uploadedImageUrl = imageUrl.trim() || null;
      if (imageFile) {
        if (imageFile.size > 8 * 1024 * 1024) throw new Error("حجم صورة الإعلان أكبر من ٨ ميجابايت.");
        const ticket = await unwrap(
          api.POST("/api/v1/media/uploads", { body: { purpose: 4 } }),
        );
        // Upload tickets may be returned as a relative API path or as an absolute API URL.
        // Always proxy the PUT through this dashboard's BFF so the server-side session token
        // is attached; sending an absolute API URL directly from the browser loses that token.
        const uploadUrl = new URL(ticket.uploadUrl, window.location.origin);
        const uploadPath = `${BASE_PATH}/bff${uploadUrl.pathname}${uploadUrl.search}`;
        const cookies = document.cookie.split("; ");
        const csrfCookie = cookies.find((entry) => entry.startsWith("malabak-admin-csrf="))
          ?? cookies.find((entry) => entry.startsWith("malabak-csrf="));
        const csrfToken = csrfCookie ? decodeURIComponent(csrfCookie.slice(csrfCookie.indexOf("=") + 1)) : "";
        if (!csrfToken) throw new Error("انتهت جلسة الإدارة. حدّث الصفحة وسجّل الدخول مجددًا.");
        const uploaded = await fetch(uploadPath, {
          method: "PUT",
          credentials: "same-origin",
          headers: { "Content-Type": imageFile.type, "x-csrf-token": csrfToken },
          body: imageFile,
        });
        if (!uploaded.ok) throw new Error("تعذّر رفع صورة الإعلان. تأكد من صيغة الصورة وحجمها ثم حاول مجددًا.");
        const result = (await uploaded.json()) as { urls?: Record<string, string> };
        uploadedImageUrl = result.urls?.large ?? result.urls?.medium ?? null;
        if (!uploadedImageUrl) throw new Error("لم يتم تجهيز صورة الإعلان.");
      }
      return unwrap(
        api.POST("/api/v1/admin/featured-venues", {
          body: {
            venueId: venueId.trim() || null,
            imageUrl: uploadedImageUrl,
            destinationType,
            slot,
            title: title || null,
            startsAtUtc: new Date(starts).toISOString(),
            endsAtUtc: new Date(ends).toISOString(),
            sortOrder: Number(sort) || 0,
          },
        }),
      );
    },
    onSuccess: async () => {
      notice.ok("تمت جدولة الإعلان بنجاح.");
      setVenueId("");
      setImageUrl("");
      setImageFile(null);
      setImagePreview("");
      setTitle("");
      setDestinationType("Venue");
      await refresh();
    },
    onError: notice.fail,
  });

  const cancel = useMutation({
    mutationFn: (id: string) =>
      unwrap(
        api.POST("/api/v1/admin/featured-venues/{placementId}/cancel", {
          params: { path: { placementId: id } },
        }),
      ),
    onSuccess: async () => {
      notice.ok("تم إيقاف العرض الترويجي.");
      await refresh();
    },
    onError: notice.fail,
  });

  const flagOn = (key: string) => flags.data?.find((f) => f.key === key)?.enabled;

  return (
    <Page>
      <PageHeader
        title="ملاعب مميزة"
        sub="تظهر للاعبين في المساحات الإعلانية. يمكنك الترويج لملعب أو رفع إعلان عام بصورة مستقلة."
        count={placements.data?.length}
      />
      {notice.node}

      {/* Feature Flags Status & Quick Toggles */}
      <div className="flex flex-wrap items-center justify-between gap-3 bg-white p-4 rounded-2xl border border-gray-200 shadow-xs">
        <div className="flex flex-wrap items-center gap-4">
          <span className="text-xs font-bold text-navy-900">مفاتيح تفعيل الإعلانات:</span>
          
          <div className="flex items-center gap-2">
            <Pill tone={flagOn("venues.featured") ? "ok" : "neutral"}>
              الاستكشاف: {flagOn("venues.featured") ? "مفعل" : "معطل"}
            </Pill>
            <button
              type="button"
              className={`${btnSmall} text-xs font-semibold`}
              disabled={toggleFlag.isPending}
              onClick={() =>
                toggleFlag.mutate({
                  key: "venues.featured",
                  enabled: !flagOn("venues.featured"),
                })
              }
            >
              {flagOn("venues.featured") ? "تعطيل" : "تفعيل"}
            </button>
          </div>

          <div className="flex items-center gap-2">
            <Pill tone={flagOn("home.sponsored") ? "ok" : "neutral"}>
              الرئيسية: {flagOn("home.sponsored") ? "مفعل" : "معطل"}
            </Pill>
            <button
              type="button"
              className={`${btnSmall} text-xs font-semibold`}
              disabled={toggleFlag.isPending}
              onClick={() =>
                toggleFlag.mutate({
                  key: "home.sponsored",
                  enabled: !flagOn("home.sponsored"),
                })
              }
            >
              {flagOn("home.sponsored") ? "تعطيل" : "تفعيل"}
            </button>
          </div>
        </div>

        <span className="text-xs text-gray-500">
          ملاحظة: الإعلان العام يحتاج صورة، أما إعلان الملعب فيحتاج اختيار ملعب منشور.
        </span>
      </div>

      {/* Scheduling Form */}
      <section className={`${card} rounded-[18px] p-5 grid md:grid-cols-3 gap-3 items-end`}>
        <Field label="وجهة الإعلان">
          <Select
            label="وجهة الإعلان"
            value={destinationType}
            onChange={(value) => {
              setDestinationType(value);
              setVenueId("");
              if (value === "Teams") setSlot("Home");
            }}
            options={DESTINATIONS}
          />
        </Field>
        {destinationType === "Venue" && (
          <Field label="الملعب">
            <Select label="الملعب" value={venueId} onChange={setVenueId} options={venueOptions} />
          </Field>
        )}
        <Field label="صورة البانر (اختيارية لإعلان الملعب)">
          <div className="flex flex-col gap-2">
            <input
              type="file"
              accept="image/png,image/jpeg,image/webp"
              onChange={(e) => {
                const file = e.target.files?.[0] ?? null;
                setImageFile(file);
                setImageUrl("");
                setImagePreview(file ? URL.createObjectURL(file) : "");
              }}
              className="block w-full text-sm text-gray-600 file:mr-3 file:rounded-lg file:border-0 file:bg-navy-900 file:px-3 file:py-2 file:text-white"
            />
            {imagePreview && <img src={imagePreview} alt="معاينة الإعلان" className="h-20 w-36 rounded-lg object-cover" />}
          </div>
        </Field>
        <Field label="المكان">
          <Select
            label="المكان"
            value={slot}
            onChange={setSlot}
            options={destinationType === "Teams" ? [SLOTS[0]] : SLOTS}
          />
        </Field>
        <Field label="العنوان الترويجي (اختياري، ٨٠ حرف)">
          <TextInput
            placeholder="مثال: خصم ٢٠٪ للحجوزات الصباحية"
            maxLength={80}
            value={title}
            onChange={(e) => setTitle(e.target.value)}
          />
        </Field>
        <Field label="تاريخ البدء">
          <TextInput type="datetime-local" value={starts} onChange={(e) => setStarts(e.target.value)} />
        </Field>
        <Field label="تاريخ الانتهاء (٩٠ يوم كحد أقصى)">
          <TextInput type="datetime-local" value={ends} onChange={(e) => setEnds(e.target.value)} />
        </Field>
        <Field label="ترتيب الأولوية">
          <TextInput
            inputMode="numeric"
            value={sort}
            onChange={(e) => setSort(e.target.value.replace(/\D/g, ""))}
            placeholder="0"
          />
        </Field>

        {selectedVenue && !selectedVenue.isPublished && (
          <div className="md:col-span-3 bg-amber-50 border border-amber-200 text-amber-900 px-4 py-3 rounded-xl text-xs flex items-center gap-2">
            <TriangleAlert className="size-4 shrink-0 text-amber-600" />
            <span>
              الملعب المحدد <strong>({selectedVenue.name})</strong> معتمد لكنه <strong>غير منشور حالياً</strong>.
              لا يمكن جدولة إعلانات إلا للملاعب المنشورة التي يمكن للاعبين حجزها.
            </span>
          </div>
        )}

        <button
          type="button"
          className={`${btnPrimary} md:col-span-3`}
          disabled={
            (destinationType === "Venue" &&
              (!/^[0-9a-f-]{36}$/i.test(venueId.trim()) ||
                (selectedVenue ? !selectedVenue.isPublished : false))) ||
            (destinationType === "Teams" && !imageUrl.trim() && !imageFile) ||
            create.isPending
          }
          onClick={() => create.mutate()}
        >
          {create.isPending ? "جاري الجدولة..." : "جدولة الإعلان"}
        </button>
      </section>

      <div className="flex items-center justify-between">
        <label className="flex gap-2 text-sm items-center cursor-pointer select-none">
          <input
            type="checkbox"
            className="rounded border-gray-300 text-navy-900 focus:ring-navy-900"
            checked={history}
            onChange={(e) => setHistory(e.target.checked)}
          />
          <span className="font-semibold text-gray-700">عرض العروض المنتهية والملغاة</span>
        </label>
      </div>

      <QueryState
        query={placements}
        isEmpty={(d) => d.length === 0}
        emptyTitle="لا توجد عروض ترويجية مجدولة"
        emptyDescription="لم يتم جدولة أي إعلانات في الصفحة الرئيسية أو قوائم البحث حتى الآن."
        emptyIcon="sparkles"
        emptyBadge="المساحات الإعلانية شاغرة"
      >
        {(list) => (
          <Table<Row>
            caption="العروض الترويجية المجدولة"
            rows={list}
            rowKey={(p) => p.id}
            columns={[
              {
                title: "وجهة الإعلان",
                cell: (p) => (
                  <div className="flex flex-col">
                    <strong className="text-navy-900">{p.venueName || p.venueId?.slice(0, 8) || "إعلان عام"}</strong>
                    {p.title && <span className="text-xs text-gray-500">{p.title}</span>}
                  </div>
                ),
              },
              {
                title: "المكان",
                cell: (p) => (
                  <span className="font-semibold text-xs text-gray-700">
                    {SLOTS.find(([k]) => k === p.slot)?.[1] ?? p.slot}
                  </span>
                ),
              },
              {
                title: "الفترة",
                cell: (p) => (
                  <span className="text-xs font-mono text-gray-600" dir="ltr">
                    {fmtDateTime(p.startsAtUtc)} إلى {fmtDateTime(p.endsAtUtc)}
                  </span>
                ),
              },
              {
                title: "الترتيب",
                cell: (p) => num(p.sortOrder),
              },
              {
                title: "الحالة",
                cell: (p) => (
                  <Pill tone={p.isCancelled ? "bad" : p.isLive ? "ok" : "neutral"}>
                    {p.isCancelled ? "ملغي" : p.isLive ? "معروض حالياً" : "مجدول"}
                  </Pill>
                ),
              },
              {
                title: "",
                cell: (p) =>
                  !p.isCancelled ? (
                    <button
                      type="button"
                      className={`${btnSmall} text-red-600 hover:bg-red-50`}
                      onClick={() => cancel.mutate(p.id)}
                      disabled={cancel.isPending}
                    >
                      إيقاف العرض
                    </button>
                  ) : null,
              },
            ]}
          />
        )}
      </QueryState>
    </Page>
  );
}
