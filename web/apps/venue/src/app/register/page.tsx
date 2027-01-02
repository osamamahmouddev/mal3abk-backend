"use client";

import React, { useEffect, useState, useTransition } from "react";
import Link from "next/link";
import { Check, Copy, ExternalLink, Eye, EyeOff, MapPin } from "lucide-react";
import { registerOwner, resendVerification, submitVenueRecommendation } from "@/app/auth-actions";
import { AuthCard, FormError, FormSuccess, authField, authPrimary } from "@/components/AuthCard";

export default function RegisterPage() {
  const [form, setForm] = useState({ fullName: "", email: "", phoneNumber: "", password: "" });
  const [recommendation, setRecommendation] = useState({ venueName: "", ownerName: "", phoneNumber: "", locationDescription: "", locationUrl: "", companyWebsite: "" });
  const [mode, setMode] = useState<"register" | "recommend">("register");
  const [showPassword, setShowPassword] = useState(false);
  const [done, setDone] = useState(false);
  const [recommendationDone, setRecommendationDone] = useState(false);
  const [copied, setCopied] = useState(false);
  const [resent, setResent] = useState(false);
  const [registrationFailed, setRegistrationFailed] = useState(false);
  const [error, setError] = useState<string | null>(null);
  // Carry ?next= (e.g. back to a staff invitation) through to sign-in; the login page only follows same-site paths.
  const [loginHref, setLoginHref] = useState("/login");
  const [recommendationHref, setRecommendationHref] = useState("/register?mode=recommend");
  useEffect(() => {
    const next = new URLSearchParams(window.location.search).get("next");
    if (next) setLoginHref(`/login?next=${encodeURIComponent(next)}`);
    if (new URLSearchParams(window.location.search).get("mode") === "recommend") setMode("recommend");
    setRecommendationHref(`${window.location.origin}/register?mode=recommend`);
  }, []);
  const [pending, startTransition] = useTransition();

  const set = (key: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [key]: e.target.value });
  const setRecommendationField = (key: keyof typeof recommendation) => (e: React.ChangeEvent<HTMLInputElement>) =>
    setRecommendation((current) => ({ ...current, [key]: e.target.value }));

  const submit = (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setRegistrationFailed(false);
    startTransition(async () => {
      const result = await registerOwner({ ...form, email: form.email.trim(), phoneNumber: form.phoneNumber.trim() });
      if (result.ok) setDone(true);
      else {
        setError(result.message);
        setRegistrationFailed(result.code === "Identity.RegistrationFailed");
      }
    });
  };

  if (done) {
    return (
      <AuthCard title="فعّل حسابك" subtitle={`بعتنالك لينك التفعيل في رسالة على الموبايل ${form.phoneNumber}. افتحه وبعدها سجّل دخول وكمّل إعداد ملعبك.`}>
        {resent && <FormSuccess>بعتنا اللينك تاني.</FormSuccess>}
        <button
          type="button"
          disabled={pending}
          onClick={() => startTransition(async () => setResent((await resendVerification(form.email)).ok))}
          className="min-h-[48px] rounded-[14px] border border-[#C9CFD9] text-navy-900 text-[15px] font-semibold"
        >
          ابعت اللينك تاني
        </button>
        <Link href={loginHref} className={`${authPrimary} flex items-center justify-center no-underline`}>
          رجوع للدخول
        </Link>
      </AuthCard>
    );
  }

  if (recommendationDone) {
    return (
      <AuthCard title="وصلنا ترشيحك" subtitle="شكراً إنك ساعدتنا نعرف ملعب جديد. فريق ملعبك هيراجع البيانات ويتواصل معاه.">
        <FormSuccess>تم تسجيل ترشيح «{recommendation.venueName.trim()}» بنجاح.</FormSuccess>
        <button type="button" onClick={() => { setRecommendationDone(false); setRecommendation({ venueName: "", ownerName: "", phoneNumber: "", locationDescription: "", locationUrl: "", companyWebsite: "" }); }} className={authPrimary}>
          ترشيح ملعب تاني
        </button>
        <Link href="/login" className="text-center text-sm font-semibold text-navy-900">رجوع لتسجيل الدخول</Link>
      </AuthCard>
    );
  }

  return (
    <AuthCard
      title={mode === "recommend" ? "رشّح ملعب بتحب تلعب فيه" : "سجّل ملعبك على ملعبك"}
      subtitle={mode === "recommend" ? "قول لنا على ملعب يستاهل يكون على ملعبك. مش محتاج تعمل حساب." : "اعمل حساب المالك الأول، وبعدها تضيف بيانات الملعب والملاعب والمواعيد."}
    >
      <div className="grid grid-cols-2 gap-1 rounded-2xl border border-[#E7EBF2] bg-[#F6F8FB] p-1" role="tablist" aria-label="اختار نوع التسجيل">
        <button type="button" role="tab" aria-selected={mode === "register"} onClick={() => setMode("register")} className={`min-h-11 rounded-xl px-2 text-sm font-bold transition-all ${mode === "register" ? "bg-white text-navy-900 shadow-sm" : "text-slate-500 hover:text-navy-900"}`}>
          تسجيل ملعب
        </button>
        <button type="button" role="tab" aria-selected={mode === "recommend"} onClick={() => setMode("recommend")} className={`min-h-11 rounded-xl px-2 text-sm font-bold transition-all ${mode === "recommend" ? "bg-white text-navy-900 shadow-sm" : "text-slate-500 hover:text-navy-900"}`}>
          ترشيح ملعب
        </button>
      </div>

      {mode === "recommend" ? (
        <form
          onSubmit={(event) => {
            event.preventDefault();
            setError(null);
            if (!recommendation.locationDescription.trim() && !recommendation.locationUrl.trim()) {
              setError("اكتب عنوان المنطقة أو ضيف لينك مكان الملعب على الخريطة.");
              return;
            }
            startTransition(async () => {
              const result = await submitVenueRecommendation(recommendation);
              if (result.ok) setRecommendationDone(true);
              else setError(result.message ?? "ماقدرناش نسجل الترشيح. راجع البيانات وجرب تاني.");
            });
          }}
          className="flex flex-col gap-3.5"
        >
          <label className="flex flex-col gap-1.5 text-sm font-semibold">
            اسم الملعب
            <input required maxLength={160} autoComplete="organization" placeholder="مثلاً: ملعب الأبطال" value={recommendation.venueName} onChange={setRecommendationField("venueName")} className={authField} />
          </label>
          <label className="flex flex-col gap-1.5 text-sm font-semibold">
            رقم تليفون الملعب
            <input required type="tel" inputMode="tel" autoComplete="tel" dir="ltr" placeholder="01xxxxxxxxx" value={recommendation.phoneNumber} onChange={setRecommendationField("phoneNumber")} className={`${authField} text-right`} />
          </label>
          <label className="flex flex-col gap-1.5 text-sm font-semibold">
            اسم صاحب الملعب <span className="font-normal text-slate-500">(لو تعرفه)</span>
            <input maxLength={120} autoComplete="name" value={recommendation.ownerName} onChange={setRecommendationField("ownerName")} className={authField} />
          </label>
          <div className="flex items-center gap-2 pt-1 text-xs font-bold text-slate-700">
            <MapPin className="size-4 text-brand-red" /> عرّفنا مكانه بأي طريقة
          </div>
          <label className="flex flex-col gap-1.5 text-sm font-semibold">
            المنطقة أو العنوان
            <input maxLength={300} autoComplete="street-address" placeholder="الحي، الشارع، أو علامة مميزة" value={recommendation.locationDescription} onChange={setRecommendationField("locationDescription")} className={authField} />
          </label>
          <label className="flex flex-col gap-1.5 text-sm font-semibold">
            لينك المكان على الخريطة
            <input type="url" dir="ltr" placeholder="https://maps.app.goo.gl/..." value={recommendation.locationUrl} onChange={setRecommendationField("locationUrl")} className={`${authField} text-right`} />
          </label>
          <span className="text-xs font-normal text-slate-500">اكتب العنوان أو حط لينك الخريطة، وممكن تضيف الاتنين.</span>
          <input aria-hidden="true" tabIndex={-1} autoComplete="off" value={recommendation.companyWebsite} onChange={setRecommendationField("companyWebsite")} className="absolute -left-[10000px] h-px w-px opacity-0" />
          <FormError message={error} />
          <button type="submit" disabled={pending} className={authPrimary}>
            {pending ? "جاري إرسال الترشيح…" : "إرسال الترشيح"}
          </button>
          <button
            type="button"
            onClick={async () => {
              try {
                await navigator.clipboard.writeText(recommendationHref);
                setCopied(true);
                window.setTimeout(() => setCopied(false), 1800);
              } catch {
                setError("انسخ الرابط من شريط المتصفح عشان تشاركه.");
              }
            }}
            className="flex min-h-10 items-center justify-center gap-2 rounded-xl border border-[#DDE3EC] text-xs font-semibold text-slate-600 hover:bg-slate-50"
          >
            {copied ? <Check className="size-3.5 text-emerald-700" /> : <Copy className="size-3.5" />}
            {copied ? "اتنسخ لينك الترشيح" : "انسخ لينك الترشيح عشان تشاركه"}
            <ExternalLink className="size-3" />
          </button>
        </form>
      ) : (
      <form onSubmit={submit} className="flex flex-col gap-3.5">
        <label className="flex flex-col gap-1.5 text-sm font-semibold">
          الاسم بالكامل
          <input required autoComplete="name" value={form.fullName} onChange={set("fullName")} className={authField} />
        </label>
        <label className="flex flex-col gap-1.5 text-sm font-semibold">
          الإيميل
          <input required type="email" dir="ltr" autoComplete="email" value={form.email} onChange={set("email")} className={`${authField} text-right`} />
        </label>
        <label className="flex flex-col gap-1.5 text-sm font-semibold">
          الموبايل
          <input
            required
            type="tel"
            dir="ltr"
            autoComplete="tel"
            placeholder="01xxxxxxxxx"
            value={form.phoneNumber}
            onChange={set("phoneNumber")}
            className={`${authField} text-right`}
          />
        </label>
        <label className="flex flex-col gap-1.5 text-sm font-semibold">
          كلمة السر
          <div className="relative w-full">
            <input
              required
              type={showPassword ? "text" : "password"}
              minLength={10}
              autoComplete="new-password"
              value={form.password}
              onChange={set("password")}
              className={`${authField} pl-11 w-full`}
            />
            <button
              type="button"
              aria-label={showPassword ? "إخفاء كلمة السر" : "إظهار كلمة السر"}
              onClick={() => setShowPassword((s) => !s)}
              className="absolute left-3 top-1/2 -translate-y-1/2 text-[#7B8494] hover:text-navy-900 transition-colors p-1 flex items-center justify-center"
            >
              {showPassword ? <EyeOff className="w-5 h-5" /> : <Eye className="w-5 h-5" />}
            </button>
          </div>
          <span className="text-xs font-normal text-[#5B6475]">١٠ حروف على الأقل.</span>
        </label>
        <FormError message={error} />
        {registrationFailed && (
          <div className="flex flex-col gap-2 text-sm">
            <Link href={loginHref} className="text-navy-900 font-semibold underline">
              سجّل دخول بحسابك
            </Link>
            <button
              type="button"
              disabled={pending}
              onClick={() => startTransition(async () => {
                const result = await resendVerification(form.email.trim());
                setResent(result.ok);
                if (!result.ok) setError(result.message ?? "تعذّر إرسال لينك التفعيل.");
              })}
              className="text-navy-900 font-semibold text-right underline disabled:opacity-50"
            >
              ابعت لينك التفعيل تاني
            </button>
            {resent && <FormSuccess>لو الحساب موجود، هيجيلك لينك التفعيل على الموبايل.</FormSuccess>}
          </div>
        )}
        <button type="submit" disabled={pending} className={authPrimary}>
          {pending ? "جاري التسجيل…" : "إنشاء الحساب"}
        </button>
        <Link href={loginHref} className="text-center text-sm font-semibold text-navy-900">
          عندك حساب؟ سجّل دخول
        </Link>
      </form>
      )}
    </AuthCard>
  );
}
