# Squad Promo Code — task tracker

**Feature:** Team reaches five qualifying active members and receives one 15% discount for one future booking.  
**Primary rules confirmed by the product owner:** five active members total including the captain; qualification requires the captain plus four newly registered accounts attributed to an external campaign invitation; a team reward is one use.  
**Repositories:** `mal3abk-backend` (source of truth for eligibility, pricing, and redemption) and `Mal3abk-mobile` (player experience).  
**Execution rule:** tasks are completed in order. A task moves `pending` → `in_progress` → `done` only after its listed acceptance criteria and tests pass. If a real blocker or failed verification prevents completion, record `failed`, its evidence, and the recovery required before continuing. Do not mark a task done on the basis of code review alone.

## Index

| ID | Task | Status | Verification gate |
|---|---|---|---|
| T01 | Confirm product rules and attribution contract | done | decisions recorded, source-of-truth contract reviewed |
| T02 | Build secure external campaign invitation and attribution | done | unit + PostgreSQL/API integration tests |
| T03 | Qualify a squad exactly once at captain + four attributed active members | done | domain unit + transaction/concurrency integration tests |
| T04 | Issue and expose the one-time squad reward | done | unit + authorization/API integration tests |
| T05 | Apply the 15% reward safely to one booking | done | pricing unit + booking integration/idempotency tests |
| T06 | Add the squad-promo mobile journey from Profile | done | use-case/repository/Cubit/widget tests, Arabic and English |
| T07 | Connect reward state to booking and redemption UI | done | mobile tests + backend contract integration tests |
| T08 | Run cross-platform acceptance, security, and rollout checks | done | full regression suite, migration review, staged smoke checklist |
| T09 | Close the gaps found in the owner review (sharing, joining, downloads, ordinary bookings, Profile card) | done | unit + widget tests in both repositories |

## Scope boundaries

- Ordinary team invitations and join codes do not count as campaign referrals.
- The API is authoritative for campaign attribution, account novelty, active membership, qualification, discount calculation, and one-time redemption. Mobile values are display-only.
- Do not add a paid attribution provider, new SDK, or vendor-specific behavior until T01 records the chosen approach and its privacy/cost implications.
- Keep the feature behind the existing referrals feature flag. A disabled flag must reject new campaign claims and discount redemption server-side.
- No production deployment or migration execution is included in this task plan unless separately authorized after the implementation and staged validation.

## Progress log

- 2027-01-01 — Created this task plan before changing product code. T01 completed after the owner confirmed redemption and referral-attribution rules. T02 completed with a separate public campaign code, server-side auth-time attribution through the identity outbox, revocation, feature-flag checks, migration, and passing unit/PostgreSQL/API/OpenAPI checks. T03 completed with durable five-member qualification, same-team active referral validation, one qualification outbox event under concurrency, and passing unit/build/format/PostgreSQL regression checks. T04 completed with one durable 15% entitlement per team, member-only status API, safe audit facts, feature-off state, and passing unit/PostgreSQL/API/OpenAPI checks. T05 completed with quote recalculation, atomic booking-side redemption, refund-aware platform subsidy settlement, a unique redemption index, and 48 targeted unit plus 11 targeted PostgreSQL/API integration tests. T06 completed with the localized mobile journey, safe sharing/app-link flow, 9 focused Flutter tests, and a successful Android dev-flavor emulator launch. T07 completed with server-gated booking quote eligibility and 17 passing localization/booking tests. The final full Flutter suite passed 3,053 tests with 67 local-service integration tests skipped, and the analyzer is clean. T08 completed after migration review, changed-file C# whitespace verification, staging-only backend and frontend deployments, and post-deployment backend/Android/web smoke checks. A final staging-only backend deployment (`53070661105`) applied the AASA/assetlinks host-isolation fix; health and platform status returned successfully, staging associations were empty, and the focused integration suite passed 7/7. Final native-link review fixed Android campaign intent filters and registered iOS flavor schemes. Android staging campaign URI launch succeeded. iOS plist configuration was verified statically because the host is Linux and has no Xcode/iOS Simulator. The frontend landing deploy was skipped because no staging project ID is configured. Production deployment and production migration remain prohibited and were not run.
- 2027-01-01 — T09 completed after the owner review. Backend: the campaign code opens and joins its team through the existing preview and accept endpoints, one active link per member, and store links on the landing page; the solution builds with 0 warnings, 1,887 unit tests (1 skipped), 13 architecture tests and 18 targeted PostgreSQL/API integration tests passed on an empty database. Mobile: sharing, the link-to-team journey, the Profile card and the discount on ordinary bookings; the unit and widget suites passed, and player and venue screens were checked in Arabic, English, dark mode, small screens and large text. Not run: a physical device, a real five-account journey, staging, and the mobile tests that need a running backend. The referrals flag was not changed.
