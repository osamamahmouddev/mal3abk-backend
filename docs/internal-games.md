# Internal games — first release

Approved scope: private intra-team games, self-service RSVP, captain/vice-captain manual A/B/bench allocation, finalization, updates/cancellation, and notifications. Existing competitive matches, rankings, bookings and payment rules remain independent.

Implementation: an InternalGame aggregate in Matches, participant children, additive EF migration, resource-authorized REST endpoints, Flutter Retrofit/repository/Cubit screens entered from the team profile, and an admin team-detail tab using the generated OpenAPI client. Existing notification outbox carries reliable events and deep links. Lists are paginated; writes use an aggregate version plus PostgreSQL xmin. No new dependencies.

Rules: only active team members read/respond, leaders manage, only confirmed attendees may be assigned, exactly 5/7/11 per side before finalization, extras can be bench/unassigned. A changed schedule invalidates RSVPs and assignments; withdrawal from A/B reopens a finalized game; a bench withdrawal preserves complete squads. Departed members are excluded and reconciled before management writes. Games do not confirm a pitch reservation or affect rankings.

Verification: domain/state-machine tests, authorization/handler tests, EF migration and concurrency integration tests, notification/deep-link checks, Flutter repo/Cubit/form tests, analysis/code generation, web typecheck/build, backend build/test/format.


## Entry points

- Player: team profile → internal games → create/details. The captain or vice-captain manages, and every member responds only for themselves.
- Admin: Teams → team details → Internal games. Inspection and cancellation use existing admin authorization, BFF and audit conventions.
- Notifications: `malabak://internal-game/{id}` opens authenticated details; the API checks current membership.

## Rollout

Apply Matches migrations (including `AddInternalGames` and the metadata-only `ConfigureInternalGameParticipantKeys`) before releasing clients. The second migration records application-generated participant IDs in EF metadata; it makes no SQL schema changes and prevents new RSVPs being tracked as updates. Other module schemas, rankings and booking/payment flows are unchanged. Deploy the API before the mobile/admin clients. No new environment variables or packages are required. Production deployment and database updates are separate from local implementation.

## Local validation (2026-12-26)

- .NET solution build: zero warnings and errors.
- Unit tests: 1,847 passed; one existing skipped test.
- Internal-game PostgreSQL/API integration tests: 13 passed, including first RSVP persistence and concurrent-write rollback.
- Architecture tests: 13 passed.
- Flutter full suite: 2,741 passed, 67 skipped; focused internal-game/deep-link suite after final widget changes: 14 passed.
- Flutter code generation completed using the documented `--force-jit` workaround for build hooks; full analysis reported no issues.
- Admin TypeScript check, production build and generated API-client freshness check passed.
- Admin Playwright tests: six passed across desktop and phone (inspection/cancellation, empty state, stale-version recovery).
- Full backend formatting verification found only the notification dictionary layout; it was corrected and the affected file passed the formatting recheck. Whitespace diff checks passed in both repositories.

Validation used local/isolated test services. Production migrations and deployment have not been run.
