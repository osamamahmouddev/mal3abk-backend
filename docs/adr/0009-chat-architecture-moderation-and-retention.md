# ADR 0009: Team and Global Chat Architecture, Moderation & Retention

- **Status:** Accepted
- **Date:** 2026-12-10
- **Area:** Teams / Community / Realtime / Compliance

## Context

Malabak needs two authenticated text-chat experiences:

1. A private room for each team, available only to current team members.
2. One global room for registered users in Egypt.

The product does not require direct messages between individual players. The chat must be real-time, must actively restrict abusive or inappropriate content, must be visible to administrators for moderation, and must limit database growth by removing messages older than 15 days.

The existing realtime infrastructure is SignalR-based and currently serves booking availability and booking updates. The current security policy requires state-changing operations to go through REST, with SignalR used for server-to-client realtime events. Groups must be server-controlled and membership must be checked server-side.

## Decisions

### Scope

- Build team chat and one global chat room.
- Do not build direct messages in the first release.
- Support text messages only in the first release.
- Do not support images, files, or links in the first release.

### Module boundary

Create a dedicated chat/community bounded context rather than coupling chat persistence to booking or match logic. The implementation must preserve the modular-monolith boundary rules and communicate with the Teams module through contracts or domain/integration events.

The final assembly/module name is to be confirmed during Phase 2 implementation. The preferred name is `Malabak.Modules.Community` because it owns the global room, team-room chat behavior, moderation, reports, bans, and retention policy.

### Realtime protocol

- Add a dedicated `/hubs/chat` SignalR hub.
- Continue using the existing WS ticket authentication flow.
- Create and validate messages through REST.
- Publish `ChatMessageCreated`, `ChatMessageDeleted`, and relevant moderation events through SignalR after the REST operation succeeds.
- Never accept arbitrary client-provided SignalR group names.
- Use server-controlled groups:
  - `chat:global`
  - `chat:team:{teamId}`
- Reconnect must obtain a fresh ticket and resynchronize message history through REST.

### Access control

- Team rooms are readable and writable only by current team members.
- A captain may delete messages in their own team room only.
- A captain cannot moderate the global room or ban a user platform-wide.
- Registered users may read and write to the global room unless they are banned or otherwise ineligible.
- Administrators may inspect retained messages, delete messages, review reports, and ban a user from one room or all chat rooms.
- Every authorization decision is server-side; client-provided roles, team membership, or room membership are never trusted.

### Moderation

The server is authoritative for moderation. Before persistence, message text is normalized to handle common whitespace, hidden-character, repeated-character, and Arabic/English obfuscation patterns. The moderation policy rejects profanity, sexual or explicit content, harassment, hate speech, threats, illegal content, links, and unsupported media payloads.

Additional controls:

- Maximum message length of 500 characters, subject to configuration.
- Per-user and per-IP rate limits.
- Duplicate/flood detection.
- User reporting for retained messages.
- Captain deletion for team-room messages.
- Administrator deletion and room/global bans.
- Stable ProblemDetails error code such as `Chat.MessageRejected`.
- Do not write rejected message text to application logs.

The first implementation uses a reviewed local moderation policy and an extensible moderation service interface. Introducing a third-party moderation provider requires a separate privacy, cost, availability, and data-processing review.

### Retention and deletion

- Retain chat message bodies for 15 days.
- A daily Hangfire job deletes messages older than the configured retention window in bounded batches.
- The cutoff uses the shared `IClock`; domain/application code must not call `DateTime.Now` or `DateTime.UtcNow` directly.
- Retention must be configurable, with 15 days as the initial default and validation preventing unsafe values.
- After deletion, retain only the minimum audit metadata required for moderation accountability; do not retain the deleted message body.
- Reports and moderation actions may retain redacted identifiers and action metadata according to the existing retention policy.

### Administration and observability

The admin dashboard will provide:

- Global-room message browsing within the retention window.
- Team-room selection and message browsing within the retention window.
- Search/filter by room, team, sender, date, and moderation status.
- Message deletion, report review, and room/global bans.
- Audit history for moderation actions.
- Metrics for accepted/rejected messages, reports, bans, SignalR connections, send latency, reconnects, and retention deletions.

Raw message bodies must not be emitted into structured logs or telemetry.

## Consequences

### Positive

- REST remains the source of truth while SignalR provides immediate delivery.
- Team privacy and admin moderation are enforced at the server boundary.
- A 15-day body-retention window controls database growth.
- The design supports future room types and a future external moderation provider without changing the mobile contract.
- Text-only scope reduces abuse, storage, and upload-security risk.

### Negative / risks

- A local moderation dictionary can have false positives and false negatives; reports and bans remain necessary.
- A single global room can become a high-fanout hotspot; metrics and rate limits are required before scaling it further.
- Admins can inspect active retained chat content, so access to moderation screens must be tightly permissioned and audited.
- Deleting message bodies after 15 days limits the evidence available for old reports; the product and legal policy must accept this tradeoff.

## Phase gate

The product owner confirmed:

1. Fifteen-day message retention.
2. Registered-user access to the global room.
3. Text-only first release with no links, images, files, or direct messages.
4. Captain deletion limited to their own team room.
5. Administrator visibility and moderation over all retained rooms.

Phase 2 adds the database model, migration, configuration, and retention-job contracts.
