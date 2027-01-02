"use client";

import Image from "next/image";
import { useState } from "react";
import { ArrowDownLeft, ArrowLeft, ArrowUpLeft, Check, MapPin, Medal, Phone, ShieldCheck, Smartphone, Trophy, Users, Zap } from "lucide-react";
import { APP_STORE_URL, GOOGLE_PLAY_URL, VENUE_DASHBOARD_URL } from "@/lib/links";

type Locale = "ar" | "en";

const content = {
  ar: {
    dir: "rtl" as const,
    language: "English",
    navHow: "طريقة الحجز",
    navTeams: "الفرق والتحديات",
    navVenue: "لأصحاب الملاعب",
    navContact: "تواصل معنا",
    ownerLogin: "دخول أصحاب الملاعب",
    tag: "اللعب أقرب مما تتخيل",
    title: "ملعبك الجاي،\nعلى بُعد خطوات.",
    intro: "اكتشف ملاعب قريبة منك، اختار الميعاد والسعر المناسب، وثبّت حجزك من موبايلك.",
    download: "حمّل التطبيق",
    available: "متاح على iPhone وAndroid",
    heroNote: "ملاعب قريبة · مواعيد واضحة · حجز من مكانك",
    howLabel: "حجز أسهل من مكالمة",
    howTitle: "من البحث للملعب في ٣ خطوات",
    steps: [
      ["اختار منطقتك", "شوف ملاعب قريبة منك وتعرّف على الأسعار والتقييمات."],
      ["حدد الميعاد", "قارن المواعيد المتاحة واختار اللي يناسب فريقك."],
      ["ثبّت الحجز", "ادفع العربون بالطريقة المتاحة وتابع تفاصيل حجزك من التطبيق."],
    ],
    teamsTag: "اللعب أحلى بالمنافسة",
    teamsTitle: "كوّن فريقك… واختاروا مين يتحدّاكم.",
    teamsBody: "اكتشف فرق قريبة منك، ابعت تحدّي وحددوا الملعب والميعاد. بعد المباراة، سجّلوا النتيجة وتابعوا ترتيبكم بين فرق المنطقة.",
    duelLabel: "تحدّي الفرق",
    teamOne: "فريق النجوم",
    teamTwo: "فريق الصقور",
    ready: "مستعد للتحدّي",
    localMatch: "القاهرة · ملعب قريب منكم",
    standings: "كل نتيجة تقرّبكم من صدارة المنطقة",
    prizeTitle: "التحدّي يوصل للبطولة",
    prizeBody: "نافسوا على المراكز الأولى، وعيشوا أجواء البطولات والجوائز مع الفرق اللي حواليكم.",
    squadReward: "كمّلوا الفريق: القائد و٤ لاعبين جدد من رابط الدعوة، وخدوا خصم ١٥٪ على الحجز الجاي.",
    venueTag: "لأصحاب الملاعب",
    venueTitle: "خلّي ملعبك أسهل في الوصول والحجز.",
    venueBody: "اعرض ملعبك ومواعيده للاعبين، وتابع الحجوزات من لوحة تحكم واحدة.",
    venueRegister: "سجّل ملعبك",
    venueRecommend: "رشّح ملعبًا",
    venueLogin: "عندك حساب؟ ادخل لوحة التحكم",
    contactEyebrow: "نتواصل معاك",
    contactTitle: "حابب فريقنا يكلمك؟",
    contactBody: "سيب رقم موبايلك ونرجعلك بخصوص إضافة ملعبك أو أي استفسار.",
    phoneLabel: "رقم الموبايل",
    phonePlaceholder: "01xxxxxxxxx",
    submit: "اطلب مكالمة",
    sending: "بنسجل طلبك…",
    successTitle: "وصلنا طلبك",
    successBody: "فريقنا هيتواصل معاك على الرقم اللي سجلته.",
    errorPhone: "اكتب رقم موبايل مصري صحيح.",
    errorGeneric: "ما قدرناش نسجل الطلب دلوقتي. جرّب تاني بعد شوية.",
    privacy: "بياناتك هتُستخدم للتواصل بخصوص طلبك فقط.",
    footer: "كل ماتش يبدأ بخطوة.",
    privacyLink: "الخصوصية",
    termsLink: "الشروط",
    play: "Google Play",
    app: "App Store",
    ownerAlt: "أنت صاحب ملعب؟",
  },
  en: {
    dir: "ltr" as const,
    language: "العربية",
    navHow: "How it works",
    navTeams: "Teams & challenges",
    navVenue: "For venue owners",
    navContact: "Contact us",
    ownerLogin: "Venue dashboard",
    tag: "Your next game is closer than you think",
    title: "Your next pitch,\na few taps away.",
    intro: "Find nearby football pitches, compare times and prices, and book from your phone.",
    download: "Get the app",
    available: "Available on iPhone and Android",
    heroNote: "Nearby pitches · Clear availability · Easy booking",
    howLabel: "A simpler way to book",
    howTitle: "From search to pitch in 3 steps",
    steps: [
      ["Choose your area", "Explore nearby pitches, prices, and player ratings."],
      ["Pick a time", "Compare available slots and choose what works for your team."],
      ["Confirm your booking", "Pay the deposit using an available method and follow your booking in the app."],
    ],
    teamsTag: "A little competition goes a long way",
    teamsTitle: "Build your squad. Pick your next rival.",
    teamsBody: "Discover teams nearby, send a challenge, and agree on a pitch and time. After the match, record the result and follow your place in the local standings.",
    duelLabel: "Team challenge",
    teamOne: "Al Nogoom",
    teamTwo: "Al Soqoor",
    ready: "Ready to play",
    localMatch: "Cairo · A pitch near you",
    standings: "Every result moves you up the local standings",
    prizeTitle: "Take the challenge to tournament day",
    prizeBody: "Compete for the top spots and enjoy tournaments and prizes alongside teams around you.",
    squadReward: "Complete your squad with a captain and 4 new players from your invite link to get 15% off its next booking.",
    venueTag: "For venue owners",
    venueTitle: "Make your pitch easier to find and book.",
    venueBody: "List your pitch and availability for players, then manage bookings from one dashboard.",
    venueRegister: "Register your venue",
    venueRecommend: "Recommend a venue",
    venueLogin: "Already have an account? Open the dashboard",
    contactEyebrow: "We’ll get back to you",
    contactTitle: "Would you like a call from our team?",
    contactBody: "Leave your mobile number and we’ll contact you about listing your pitch or answering a question.",
    phoneLabel: "Mobile number",
    phonePlaceholder: "01xxxxxxxxx",
    submit: "Request a call",
    sending: "Sending your request…",
    successTitle: "Your request is in",
    successBody: "Our team will contact you using the number you provided.",
    errorPhone: "Enter a valid Egyptian mobile number.",
    errorGeneric: "We couldn’t send your request. Please try again shortly.",
    privacy: "We’ll use your details only to respond to this request.",
    footer: "Every match starts somewhere.",
    privacyLink: "Privacy",
    termsLink: "Terms",
    play: "Google Play",
    app: "App Store",
    ownerAlt: "Own a football pitch?",
  },
};

export function LandingPage({ locale }: { locale: Locale }) {
  const t = content[locale];
  const [phone, setPhone] = useState("");
  const [error, setError] = useState("");
  const [sent, setSent] = useState(false);
  const [busy, setBusy] = useState(false);

  const submit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const digits = phone.replace(/\D/g, "");
    if (!/^01[0125]\d{8}$/.test(digits)) {
      setError(t.errorPhone);
      return;
    }
    setBusy(true);
    setError("");
    try {
      const response = await fetch("/api/waitlist", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ phone: digits, audience: "venue", chosenPlan: null }),
      });
      if (!response.ok) throw new Error("Callback request failed");
      setSent(true);
    } catch {
      setError(t.errorGeneric);
    } finally {
      setBusy(false);
    }
  };

  const venueRegisterUrl = VENUE_DASHBOARD_URL;
  const venueRecommendUrl = "https://venue.mal3apk.com/register?mode=recommend";
  const storeLinks = [
    { href: GOOGLE_PLAY_URL, src: "/images/google-play.svg", alt: t.play, width: 170, height: 51 },
    { href: APP_STORE_URL, src: "/images/app-store.svg", alt: t.app, width: 170, height: 51 },
  ];

  return (
    <main className="site" lang={locale} dir={t.dir}>
      <header className="topbar">
        <div className="container topbar-inner">
          <a className="brand" href={locale === "ar" ? "/" : "/en"} aria-label="Mal3abk">
            <Image src="/images/logo-horizontal-darkbg.svg" alt="ملعبك" width={145} height={48} priority />
          </a>
          <nav className="main-nav" aria-label={locale === "ar" ? "التنقل الرئيسي" : "Main navigation"}>
            <a href="#how">{t.navHow}</a>
            <a href="#teams">{t.navTeams}</a>
            <a href="#venues">{t.navVenue}</a>
            <a href="#contact">{t.navContact}</a>
          </nav>
          <div className="nav-actions">
            <a className="language-link" href={locale === "ar" ? "/en" : "/"} lang={locale === "ar" ? "en" : "ar"}>
              {t.language}
            </a>
            <a className="button button-small" href={venueRegisterUrl}>{t.ownerLogin}</a>
          </div>
          <div className="mobile-actions">
            <a className="mobile-language" href={locale === "ar" ? "/en" : "/"} lang={locale === "ar" ? "en" : "ar"}>{t.language}</a>
            <a className="mobile-venue-link" href="#teams">{t.navTeams}</a>
          </div>
        </div>
      </header>

      <section className="hero">
        <div className="field-lines" aria-hidden="true" />
        <div className="container hero-grid">
          <div className="hero-copy">
            <span className="eyebrow"><span className="eyebrow-dot" />{t.tag}</span>
            <h1>{t.title}</h1>
            <p className="hero-intro">{t.intro}</p>
            <div className="download-row" aria-label={t.download}>
              {storeLinks.map((store) => (
                <a key={store.href} href={store.href} target="_blank" rel="noopener noreferrer" aria-label={`${t.download}: ${store.alt}`}>
                  <Image src={store.src} alt={store.alt} width={store.width} height={store.height} />
                </a>
              ))}
            </div>
            <p className="availability"><Smartphone size={16} strokeWidth={1.8} />{t.available}</p>
            <div className="hero-note"><span className="hero-note-mark" />{t.heroNote}</div>
          </div>
          <div className="hero-product" aria-label={locale === "ar" ? "لقطة من تطبيق ملعبك" : "Mal3abk app preview"}>
            <div className="image-glow" />
            <div className="app-shot-frame">
              <Image src="/images/app-home-screen.png" alt={locale === "ar" ? "الشاشة الرئيسية الحقيقية لتطبيق ملعبك" : "The real Mal3abk app home screen"} width={1180} height={2556} priority className="app-shot" />
            </div>
            <div className="pitch-stamp"><MapPin size={16} />{locale === "ar" ? "ملاعب قريبة منك" : "Pitches around you"}</div>
          </div>
        </div>
      </section>

      <section className="how-section" id="how">
        <div className="container">
          <div className="section-heading">
            <span className="section-kicker">{t.howLabel}</span>
            <h2>{t.howTitle}</h2>
          </div>
          <div className="steps-grid">
            {t.steps.map(([title, description], index) => (
              <article className="step" key={title}>
                <span className="step-number">0{index + 1}</span>
                <div className="step-rule" />
                <h3>{title}</h3>
                <p>{description}</p>
              </article>
            ))}
          </div>
        </div>
      </section>

      <section className="challenge-section" id="teams">
        <div className="container challenge-layout">
          <div className="challenge-copy">
            <span className="section-kicker">{t.teamsTag}</span>
            <h2>{t.teamsTitle}</h2>
            <p>{t.teamsBody}</p>
            <div className="challenge-reward">
              <div className="reward-icon"><Trophy size={20} /></div>
              <div>
                <b>{t.prizeTitle}</b>
                <span>{t.prizeBody}</span>
              </div>
            </div>
            <div className="squad-reward"><Medal size={18} /><span>{t.squadReward}</span></div>
          </div>
          <div className="duel-card" aria-label={t.duelLabel}>
            <div className="duel-field-lines" aria-hidden="true" />
            <div className="duel-topline"><span className="duel-live" />{t.duelLabel}<span className="duel-season">VS</span></div>
            <div className="duel-matchup">
              <div className="duel-team duel-team-blue">
                <span className="duel-crest">ن</span>
                <b>{t.teamOne}</b>
                <small>{t.ready}</small>
              </div>
              <div className="duel-flash" aria-hidden="true"><span>VS</span><Zap size={23} fill="currentColor" /></div>
              <div className="duel-team duel-team-red">
                <span className="duel-crest">ص</span>
                <b>{t.teamTwo}</b>
                <small>{t.ready}</small>
              </div>
            </div>
            <div className="duel-location"><MapPin size={15} />{t.localMatch}</div>
            <div className="duel-standing"><span className="standing-mark"><Trophy size={15} /></span>{t.standings}</div>
          </div>
        </div>
      </section>

      <section className="venues-section" id="venues">
        <div className="container venues-card">
          <div className="venues-content">
            <span className="section-kicker">{t.venueTag}</span>
            <h2>{t.venueTitle}</h2>
            <p>{t.venueBody}</p>
            <div className="venue-actions">
              <a className="button button-light" href={venueRegisterUrl}>{t.venueRegister}<ArrowUpLeft size={18} /></a>
              <a className="button button-outline" href={venueRecommendUrl}>{t.venueRecommend}<ArrowDownLeft size={18} /></a>
            </div>
            <a className="venue-login-link" href={venueRegisterUrl}>{t.venueLogin}<ArrowLeft size={15} /></a>
          </div>
          <div className="venue-graphic" aria-hidden="true">
            <div className="venue-pitch">
              <span className="pitch-center-circle" />
              <span className="pitch-goal pitch-goal-top" />
              <span className="pitch-goal pitch-goal-bottom" />
            </div>
            <div className="venue-dashboard-card"><span /><span /><span /><span /><span /></div>
            <div className="venue-owner-mark"><Users size={22} /><Check size={13} /></div>
          </div>
        </div>
      </section>

      <section className="contact-section" id="contact">
        <div className="container contact-grid">
          <div className="contact-copy">
            <span className="section-kicker">{t.contactEyebrow}</span>
            <h2>{t.contactTitle}</h2>
            <p>{t.contactBody}</p>
            <div className="contact-privacy"><ShieldCheck size={17} />{t.privacy}</div>
          </div>
          <div className="contact-card">
            {sent ? (
              <div className="form-success" role="status">
                <span className="success-icon"><Check size={23} /></span>
                <h3>{t.successTitle}</h3>
                <p>{t.successBody}</p>
              </div>
            ) : (
              <form onSubmit={submit}>
                <label htmlFor="callback-phone">{t.phoneLabel}</label>
                <div className="phone-field">
                  <Phone size={18} aria-hidden="true" />
                  <input id="callback-phone" type="tel" inputMode="tel" autoComplete="tel" dir="ltr" value={phone} onChange={(event) => { setPhone(event.target.value); setError(""); }} placeholder={t.phonePlaceholder} aria-invalid={Boolean(error)} aria-describedby={error ? "callback-error" : undefined} />
                </div>
                {error && <p id="callback-error" className="form-error" role="alert">{error}</p>}
                <button className="button button-submit" type="submit" disabled={busy}>{busy ? t.sending : t.submit}<ArrowUpLeft size={17} /></button>
              </form>
            )}
          </div>
        </div>
      </section>

      <footer className="footer">
        <div className="container footer-inner">
          <div className="footer-brand">
            <Image src="/images/logo-horizontal-darkbg.svg" alt="ملعبك" width={132} height={44} />
            <span>{t.footer}</span>
          </div>
          <div className="footer-links">
            <a href="/privacy">{t.privacyLink}</a>
            <a href="/terms">{t.termsLink}</a>
          </div>
          <span className="copyright">© {new Date().getFullYear()} Mal3abk</span>
        </div>
      </footer>
    </main>
  );
}
