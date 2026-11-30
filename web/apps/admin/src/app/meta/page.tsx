"use client";

import React, { useEffect, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { CheckCircle2, CircleAlert, Send, XCircle } from "lucide-react";
import { KpiCard, Page, PageHeader, Pill, SectionCard, Switch, btnOutline, btnSmall, inputClass, muted, toArabicDigits } from "@/components/ui";
import { QueryState, fmtDateTime, useNotice } from "@/components/admin";
import { api, unwrap } from "@/lib/api";

const FLAG = "marketing.meta_capi";
const TEST_CODE = "marketing.meta_test_event_code";

const EVENT: Record<string, string> = { Lead: "تسجيل في قائمة الانتظار", PageView: "حدث اختبار" };
const SOURCE: Record<string, string> = { waitlist: "صفحة الهبوط", admin_test: "اختبار من هنا" };

/**
 * The Meta (Facebook/Instagram ads) integration: the landing pixel and the server Conversions API, whether they are set
 * up, the switch, a test event and what was sent lately. The Conversions API token is never shown, only whether it is set.
 */
export default function MetaPage() {
  const queryClient = useQueryClient();
  const notice = useNotice();
  const [testCode, setTestCode] = useState("");

  const status = useQuery({ queryKey: ["admin-meta"], queryFn: () => unwrap(api.GET("/api/v1/admin/integrations/meta")) });
  useEffect(() => {
    if (status.data) setTestCode(status.data.testEventCode ?? "");
  }, [status.data]);

  const refresh = () => queryClient.invalidateQueries({ queryKey: ["admin-meta"] });

  const toggle = useMutation({
    mutationFn: (enabled: boolean) =>
      unwrap(api.PUT("/api/v1/admin/feature-flags/{key}", { params: { path: { key: FLAG } }, body: { enabled, reason: "تعديل من شاشة إعلانات Meta" } })),
    onSuccess: async (_, enabled) => {
      notice.ok(enabled ? "إرسال الأحداث لـ Meta اشتغل." : "إرسال الأحداث لـ Meta اتوقف.");
      await refresh();
    },
    onError: notice.fail,
  });

  const saveCode = useMutation({
    mutationFn: () =>
      unwrap(api.PUT("/api/v1/admin/settings/{key}", { params: { path: { key: TEST_CODE } }, body: { value: testCode.trim(), reason: "كود اختبار Meta" } })),
    onSuccess: async () => {
      notice.ok(testCode.trim() ? "كود الاختبار اتحفظ: الأحداث هتظهر في «Test events» ومش هتتحسب." : "كود الاختبار اتشال: الأحداث بقت بتتحسب عادي.");
      await refresh();
    },
    onError: notice.fail,
  });

  const test = useMutation({
    mutationFn: () => unwrap(api.POST("/api/v1/admin/integrations/meta/test", { body: { testEventCode: testCode.trim() || null } })),
    onSuccess: async (r) => {
      if (r.sent) notice.ok("حدث الاختبار وصل لـ Meta: افتح Events Manager ← Test events.");
      else notice.fail(new Error(r.error === "TEST_CODE_REQUIRED" ? "اكتب كود الاختبار من Events Manager الأول." : `Meta رفض الحدث: ${r.error}`));
      await refresh();
    },
    onError: notice.fail,
  });

  return (
    <Page>
      <PageHeader title="إعلانات Meta" sub="قياس إعلانات فيسبوك وإنستجرام: البكسل في صفحة الهبوط، والأحداث من السيرفر (Conversions API)." />
      {notice.node}

      <QueryState query={status}>
        {(s) => (
          <>
            <div className="grid grid-cols-2 lg:grid-cols-4 gap-3">
              <KpiCard label="اتبعت آخر ٢٤ ساعة" value={toArabicDigits(s.sent24h)} tone="green" icon={<CheckCircle2 className="size-4" />} />
              <KpiCard label="فشل آخر ٢٤ ساعة" value={toArabicDigits(s.failed24h)} tone={s.failed24h ? "red" : "slate"} icon={<XCircle className="size-4" />} />
              <KpiCard label="اتبعت آخر ٧ أيام" value={toArabicDigits(s.sent7d)} hint={`فشل ${toArabicDigits(s.failed7d)}`} />
              <KpiCard label="آخر حدث وصل" value={s.lastSentAtUtc ? fmtDateTime(s.lastSentAtUtc) : "—"} />
            </div>

            <SectionCard title="الإعداد" sub="الأحداث بتتبعت بس للي وافق على ملفات القياس في صفحة الهبوط، ورقم الموبايل بيوصل لـ Meta مشفّر (SHA-256).">
              <div className="flex flex-col gap-3 text-sm">
                <Row label="Pixel ID">
                  <code dir="ltr" className="text-[13px]">{s.pixelId || "—"}</code>
                </Row>
                <Row label="توكن Conversions API">
                  {s.conversionsApiConfigured ? (
                    <Pill tone="ok">متسجّل على السيرفر</Pill>
                  ) : (
                    <span className="flex flex-wrap items-center gap-2">
                      <Pill tone="bad">مش متسجّل</Pill>
                      <span className={`text-[12px] ${muted}`}>
                        ضيفه كـ GitHub secret باسم <code dir="ltr">MALABAK_META_CONVERSIONS_API_TOKEN</code> واعمل ديبلوي.
                      </span>
                    </span>
                  )}
                </Row>
                <Row label="إرسال الأحداث من السيرفر">
                  <span className="flex items-center gap-2">
                    <Switch on={s.conversionsApiEnabled} label="إرسال الأحداث لـ Meta" disabled={toggle.isPending} onToggle={() => toggle.mutate(!s.conversionsApiEnabled)} />
                    <span className={`text-[12px] ${muted}`}>{s.conversionsApiEnabled ? "شغّال" : "متوقف"}</span>
                  </span>
                </Row>
                {s.conversionsApiEnabled && !s.conversionsApiConfigured && (
                  <p className="flex items-center gap-1.5 text-[12px] text-[#7A4D00]">
                    <CircleAlert className="size-3.5" />
                    المفتاح شغّال بس التوكن ناقص، فمفيش أحداث هتتبعت لحد ما يتسجّل.
                  </p>
                )}
              </div>
            </SectionCard>

            <SectionCard title="اختبار" sub="من Events Manager ← Test events انسخ كود الاختبار. طول ما الكود محفوظ، أحداث الموقع بتظهر هناك ومش بتتحسب في الحملات.">
              <div className="flex flex-wrap items-center gap-2">
                <input dir="ltr" value={testCode} maxLength={40} onChange={(e) => setTestCode(e.target.value)} placeholder="TEST12345" aria-label="كود الاختبار" className={`${inputClass} max-w-[220px]`} />
                <button type="button" className={btnOutline} disabled={saveCode.isPending || testCode.trim() === (s.testEventCode ?? "")} onClick={() => saveCode.mutate()}>
                  {!testCode.trim() && s.testEventCode ? "شيل الكود" : "حفظ الكود"}
                </button>
                <button type="button" className={`${btnSmall} border border-slate-200`} disabled={test.isPending || !s.conversionsApiConfigured} onClick={() => test.mutate()}>
                  <Send className="size-3.5" />
                  {test.isPending ? "جاري…" : "ابعت حدث اختبار"}
                </button>
              </div>
            </SectionCard>

            <SectionCard title="آخر الأحداث" sub="بتتمسح لوحدها بعد ٣٠ يوم. مفيش أي بيانات شخصية متخزنة هنا.">
              {s.recent.length === 0 ? (
                <p className={`text-[13px] ${muted}`}>لسه مفيش أحداث اتبعتت.</p>
              ) : (
                <ul className="flex flex-col divide-y divide-[#EEF0F5]">
                  {s.recent.map((e) => (
                    <li key={e.id} className="py-2.5 flex flex-wrap items-center gap-2 text-[13px]">
                      <Pill tone={e.status === "sent" ? "ok" : "bad"}>{e.status === "sent" ? "وصل" : "فشل"}</Pill>
                      <strong>{EVENT[e.eventName] ?? e.eventName}</strong>
                      <span className={muted}>{SOURCE[e.source] ?? e.source}</span>
                      {e.isTest && <Pill tone="neutral">اختبار</Pill>}
                      <span className={`ms-auto text-[12px] ${muted}`}>{fmtDateTime(e.createdAtUtc)}</span>
                      {e.error && (
                        <span dir="ltr" className="basis-full text-[12px] text-[#A8261C] break-words">
                          {e.error}
                        </span>
                      )}
                    </li>
                  ))}
                </ul>
              )}
            </SectionCard>
          </>
        )}
      </QueryState>
    </Page>
  );
}

function Row({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-2 border-b border-[#EEF0F5] last:border-b-0 pb-3 last:pb-0">
      <span className={`text-[13px] font-semibold ${muted}`}>{label}</span>
      {children}
    </div>
  );
}
