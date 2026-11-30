"use client";

import React, { useEffect, useState } from "react";
import Script from "next/script";

/** Meta (Facebook/Instagram ads) pixel id: public, it is in every page that loads the pixel. */
const PIXEL_ID = process.env.NEXT_PUBLIC_META_PIXEL_ID || "1744295107419881";
const CONSENT_KEY = "malabak-ads-consent";
const CONSENT_EVENT = "malabak-ads-consent";

type Consent = "granted" | "denied";

declare global {
  interface Window {
    fbq?: (...args: unknown[]) => void;
  }
}

function readConsent(): Consent | null {
  try {
    const value = window.localStorage.getItem(CONSENT_KEY);
    return value === "granted" || value === "denied" ? value : null;
  } catch {
    return null;
  }
}

/** Whether the visitor agreed to ad measurement: the waitlist only tells the server to report a Lead when they did. */
export function hasAdsConsent(): boolean {
  return typeof window !== "undefined" && readConsent() === "granted";
}

/** Reports a sign-up from the browser. The same id goes to the server, so Meta counts it once. */
export function trackLead(eventId: string) {
  if (hasAdsConsent()) window.fbq?.("track", "Lead", {}, { eventID: eventId });
}

/** A random id shared by the browser and server copies of one event. */
export function newEventId(): string {
  return typeof crypto !== "undefined" && "randomUUID" in crypto ? crypto.randomUUID().replace(/-/g, "") : `${Date.now()}${Math.random().toString(36).slice(2)}`;
}

/**
 * Loads the Meta pixel only after the visitor agrees (Law 151/2020: no tracking without consent), and asks once with a
 * small bar. Declining keeps the page free of any Meta code.
 */
export function MetaPixel() {
  const [consent, setConsent] = useState<Consent | null | undefined>(undefined);

  useEffect(() => {
    setConsent(readConsent());
    const sync = () => setConsent(readConsent());
    window.addEventListener(CONSENT_EVENT, sync);
    return () => window.removeEventListener(CONSENT_EVENT, sync);
  }, []);

  const decide = (value: Consent) => {
    try {
      window.localStorage.setItem(CONSENT_KEY, value);
    } catch {
      // Without storage the choice lasts for this visit only.
    }
    setConsent(value);
    window.dispatchEvent(new Event(CONSENT_EVENT));
  };

  return (
    <>
      {consent === "granted" && (
        <Script id="meta-pixel" strategy="afterInteractive">
          {`!function(f,b,e,v,n,t,s){if(f.fbq)return;n=f.fbq=function(){n.callMethod?n.callMethod.apply(n,arguments):n.queue.push(arguments)};if(!f._fbq)f._fbq=n;n.push=n;n.loaded=!0;n.version='2.0';n.queue=[];t=b.createElement(e);t.async=!0;t.src=v;s=b.getElementsByTagName(e)[0];s.parentNode.insertBefore(t,s)}(window,document,'script','https://connect.facebook.net/en_US/fbevents.js');fbq('init','${PIXEL_ID}');fbq('track','PageView');`}
        </Script>
      )}
      {consent === null && (
        <div role="dialog" aria-label="ملفات القياس" className="consent-bar">
          <p>
            بنستخدم ملفات قياس (Meta Pixel) عشان نعرف إعلاناتنا بتوصل لمين. موافق؟{" "}
            <a href="/privacy">سياسة الخصوصية</a>
          </p>
          <div className="consent-actions">
            <button type="button" className="consent-yes" data-track="consent:accept" onClick={() => decide("granted")}>
              موافق
            </button>
            <button type="button" className="consent-no" data-track="consent:decline" onClick={() => decide("denied")}>
              لا شكراً
            </button>
          </div>
        </div>
      )}
    </>
  );
}
