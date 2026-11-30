"use client";

import { useEffect } from "react";

/**
 * First-party, anonymous analytics for the landing page: which sections a visit reaches, how far it scrolls, what it
 * clicks, and whether it signs up. No cookies and no personal data: the visit id is random and lives only in this
 * tab's sessionStorage, so it ends when the tab closes. Events are batched and sent to our own API.
 */

type Event = { name: string; target?: string | null; value?: number | null };

const SESSION_KEY = "malabak-visit";
const queue: Event[] = [];
let flushTimer: ReturnType<typeof setTimeout> | null = null;

function visitId(): string {
  try {
    const existing = window.sessionStorage.getItem(SESSION_KEY);
    if (existing) return existing;
    const id = crypto.randomUUID();
    window.sessionStorage.setItem(SESSION_KEY, id);
    return id;
  } catch {
    // No storage: one id for this page load only.
    (window as unknown as { __malabakVisit?: string }).__malabakVisit ??= crypto.randomUUID();
    return (window as unknown as { __malabakVisit: string }).__malabakVisit;
  }
}

function context() {
  const params = new URLSearchParams(window.location.search);
  let referrerHost: string | null = null;
  try {
    const ref = document.referrer ? new URL(document.referrer) : null;
    referrerHost = ref && ref.host !== window.location.host ? ref.host : null;
  } catch {
    referrerHost = null;
  }

  const width = window.innerWidth;
  return {
    device: width < 768 ? "mobile" : width < 1024 ? "tablet" : "desktop",
    referrerHost,
    utmSource: params.get("utm_source") || (params.has("fbclid") ? "facebook" : null),
    utmCampaign: params.get("utm_campaign"),
  };
}

function flush(useBeacon = false) {
  if (flushTimer) {
    clearTimeout(flushTimer);
    flushTimer = null;
  }

  if (queue.length === 0) return;
  const body = JSON.stringify({ sessionId: visitId(), context: context(), events: queue.splice(0, 30) });
  if (useBeacon && navigator.sendBeacon) {
    navigator.sendBeacon("/api/analytics", new Blob([body], { type: "application/json" }));
  } else {
    fetch("/api/analytics", { method: "POST", headers: { "Content-Type": "application/json" }, body, keepalive: true }).catch(() => {});
  }

  if (queue.length > 0) flush(useBeacon);
}

/** Records one landing event; sent within a few seconds, or right away when the page is hidden. */
export function trackLanding(name: string, target?: string | null, value?: number | null) {
  if (typeof window === "undefined") return;
  queue.push({ name, target: target ?? null, value: value ?? null });
  if (queue.length >= 20) flush();
  else flushTimer ??= setTimeout(() => flush(), 4000);
}

/** Where on the page an element is: its section id, or the header, footer or top screen. */
function placeOf(el: Element): string {
  const section = el.closest("section[id]");
  if (section) return section.id;
  if (el.closest("nav")) return "nav";
  if (el.closest("footer")) return "footer";
  return "hero";
}

/** A short, stable name for a clicked control: its data-track, else where it is and what it says. */
function labelOf(el: HTMLElement): string {
  const explicit = el.getAttribute("data-track");
  if (explicit) return explicit;
  // innerText keeps the line breaks between stacked words ("قريباً على" / "App Store"), textContent glues them.
  const text = (el.getAttribute("aria-label") || el.innerText || el.textContent || "").replace(/\s+/g, " ").trim().slice(0, 40);
  return `${placeOf(el)}:${text || el.tagName.toLowerCase()}`;
}

export function LandingAnalytics() {
  useEffect(() => {
    trackLanding("view");

    // Sections reached: each counted once per visit when its top passes the middle of the screen (a tall section on a
    // phone is never a third visible at once, so a share-of-section threshold would miss it).
    const seen = new Set<string>();
    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          const id = (entry.target as HTMLElement).id;
          if (entry.isIntersecting && id && !seen.has(id)) {
            seen.add(id);
            trackLanding("section", id);
          }
        }
      },
      { rootMargin: "0px 0px -50% 0px", threshold: 0 },
    );
    document.querySelectorAll("section[id]").forEach((s) => observer.observe(s));

    // Scroll depth milestones.
    const marks = new Set<number>();
    const onScroll = () => {
      const max = document.documentElement.scrollHeight - window.innerHeight;
      const pct = max <= 0 ? 100 : Math.round((window.scrollY / max) * 100);
      for (const m of [25, 50, 75, 100]) {
        if (pct >= m && !marks.has(m)) {
          marks.add(m);
          trackLanding("scroll", null, m);
        }
      }
    };
    window.addEventListener("scroll", onScroll, { passive: true });

    // Clicks on links, buttons and FAQ questions (never on what is typed).
    const onClick = (e: MouseEvent) => {
      const el = (e.target as Element | null)?.closest<HTMLElement>("a, button, summary, [data-track]");
      if (el) trackLanding("click", labelOf(el));
    };
    document.addEventListener("click", onClick, { capture: true });

    // Time actually spent on the page (visible), reported when it is hidden or closed.
    let visibleSince = document.visibilityState === "visible" ? Date.now() : 0;
    let engaged = 0;
    const onVisibility = () => {
      if (document.visibilityState === "hidden") {
        if (visibleSince) engaged += Date.now() - visibleSince;
        visibleSince = 0;
        trackLanding("leave", null, Math.round(engaged / 1000));
        flush(true);
      } else {
        visibleSince = Date.now();
      }
    };
    document.addEventListener("visibilitychange", onVisibility);
    const onHide = () => flush(true);
    window.addEventListener("pagehide", onHide);

    return () => {
      observer.disconnect();
      window.removeEventListener("scroll", onScroll);
      document.removeEventListener("click", onClick, { capture: true });
      document.removeEventListener("visibilitychange", onVisibility);
      window.removeEventListener("pagehide", onHide);
    };
  }, []);

  return null;
}
