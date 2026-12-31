# Managed notification campaigns

## Context
Admins need editable daily/weekly/one-time campaigns and immediate public marketing messages, using the existing Notifications outbox and FCM pipeline.

## Decision
Keep this within Notifications with durable optimistic-concurrency send runs, recipient cursors, generation-based cancellation and unique per-day reservations. Use Africa/Cairo wall-clock schedules and explicit marketing consent. Public admin-authored marketing copy may appear as the push body; transactional/security push bodies remain generic. Hidden inbox records support push-only campaign consent. Add three strictly allowlisted player deep links.

## Alternatives
Per-campaign cron registrations lose durable progress and complicate edits across multiple hosts. A new messaging provider or external scheduler adds unnecessary dependencies. Reusing transactional categories would bypass marketing consent and is rejected.

## Consequences
A database migration and API/admin deployment are required. Updated mobile clients understand the new destinations; older clients retain the notification details fallback. Cancellation stops pending work but cannot recall a network send already in flight. The daily campaign defaults to 19:00 Cairo and is adjustable in admin. Tests never use real push providers or production recipients.

The audience reads current marketing consent through the Identity public contract, including existing mobile privacy opt-ins that have no Notifications preference row. A missing channel preference inherits a recorded grant; an explicit withdrawal is checked again at delivery and always vetoes enabled channel preferences. This avoids double-writing consent across module databases or requiring a mobile release to connect the existing switch. The bounded account cursor includes non-player rows for pagination correctness; only active player recipients with consent/channel opt-in are queued.
