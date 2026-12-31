# PRD — Malabak (ملعبك) Football Community & Pitch Booking Platform

## 1. Executive Summary & Vision
Malabak (ملعبك) is a comprehensive football ecosystem tailored for the Egyptian market. It unites three major products under one unified backend architecture:
1. **Player App (Mobile-First):** Discover venues, browse real-time pitch availability, reserve slots, upload manual payment proofs, create teams, schedule challenges, and track match rankings.
2. **Venue Dashboard (Web, Desktop-First):** Manage pitches, configure operating hours (including overnight slots crossing midnight), set dynamic pricing rules, review payment proofs, confirm reservations, and analyze operational KPIs.
3. **Admin Dashboard (Web):** System governance, venue verification and approval queues, subscription tier management (SaaS), audit log inspections, and dispute moderation.

Venue availability is closed by default. A venue owner must explicitly activate a weekday and set its operating window before players can request bookings for that day. Inactive weekdays remain unavailable and are not represented as real bookings.

---

## 2. Core Market Specifications
- **Primary Market:** Egypt.
- **Languages:** Arabic (RTL, primary default) and English (LTR).
- **Currency:** Egyptian Pound (`EGP` / `ج.م`).
- **Time Zone:** `Africa/Cairo` (accounting for Egypt Daylight Saving Time transitions; never hardcode offset).

---

## 3. Product Architecture & Bounded Contexts
- **Identity:** Dual authentication pathways (Phone OTP for players, Email/Password + 2FA for Venue Staff & Platform Admins). Role-based & Resource-based access control.
- **Venues:** Venue listings, pitch configurations, sports facilities, operating hours, cancellation policies.
- **Booking:** Booking lifecycle aggregate (`Draft` -> `PendingDeposit` -> `ProofSubmitted` -> `UnderReview` -> `Confirmed` / `Rejected` / `Expired` / `Cancelled` / `Completed` / `NoShow`).
- **Payments:** Manual payment method aggregation (InstaPay, Vodafone Cash, Bank Transfer), proof upload, review and verification workflows.
- **Teams & Matches:** Football squads, captaincy permissions, invitations, match challenges, bilateral result reporting, dispute handling, and ranking strategy calculation.
- **Subscriptions:** Venue SaaS tier limits, quota verification (`IEntitlementService`), billing records.
- **Notifications & Audit:** Outbox-driven transactional notifications (In-app + FCM), immutable audit logs.

## Internal team games (first release)

Team captains and vice-captains can create private internal games for active team members. Members submit their own Going/Maybe/NotGoing RSVP before the response deadline; non-responders are visible. Leaders manually allocate confirmed attendees to A, B or bench, and finalize only when both playing sides contain exactly 5, 7 or 11 players. Withdrawals or departures that leave a playing side short require finalization again; a reserve withdrawal does not invalidate complete sides. Changing the time, duration or location clears RSVPs and allocation. Management writes check the game version and active membership. Games are independent of competitive results/rankings and do not create or confirm bookings. The mobile app owns player flows, while the admin team page provides inspection and reasoned audited cancellation. Outbox notifications cover creation, rescheduling, finalization, reopening, cancellation and a reminder to unanswered active members.

## Managed notification campaigns

Admins can maintain bilingual message pools, daily/weekly/one-time schedules in Africa/Cairo, pause/delete campaigns and messages, and request immediate sends. One daily rotating campaign is seeded for 19:00 Cairo. Marketing is opt-in; only active player accounts with enabled marketing channels are eligible. Automatic campaigns allow one marketing message per user per Cairo day and yield to transactional notifications that day; explicit manual sends bypass this daily cap and remain idempotent per request. Pausing, editing or deleting cancels pending work through a generation fence; sent notifications remain historical records. Delivery runs snapshot text and expose fanout and actual device delivery counts separately. Missed schedules produce at most one catch-up, never a replay burst. Concurrent schedulers use database concurrency and unique occurrence constraints. No production broadcasts are issued during implementation/tests.
