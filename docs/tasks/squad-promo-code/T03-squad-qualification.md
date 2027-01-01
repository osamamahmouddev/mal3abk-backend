# T03 — Qualify a squad at captain plus four attributed active members

**Status:** done  
**Depends on:** T02  
**Repository:** `mal3abk-backend`

## Scope

Implement server-side qualification as five active team members total, including the captain, where the other four members each have a valid external campaign attribution for this team. Count only active membership. Make the transition idempotent and safe under concurrent joins/claims. Existing team invite and join-request flows remain unaffected and do not satisfy campaign referral slots.

## Acceptance criteria

- A team cannot qualify with fewer than four distinct, eligible, externally attributed non-captain accounts.
- Inactive/departed members, duplicate accounts, captain self-attribution, and internal invitation joins do not count.
- Concurrent qualifying joins produce one qualification transition and one corresponding domain event/reward trigger.
- Later member departure does not silently mint a second reward; lifecycle semantics are documented and tested.
- Module boundaries use public contracts/domain events rather than cross-module DbContext access.

## Tests

- Domain/application unit tests for counts 0–5, inactive members, duplicate attribution, wrong team, and repeated evaluation.
- PostgreSQL integration/concurrency test with parallel join/claim requests proving exactly one qualification event.
- Existing team invitation and join-request regression suites pass.

## Completion evidence

- Added `SquadPromoQualification` with a database-unique team key and one qualification domain event. The Teams outbox is now registered so membership/qualification events persist transactionally.
- Eligibility requires an active captain and at least four distinct, attributed accounts that are active members of that same team. Ordinary team joins cannot create referral rows. Existing/new referral replays and member-joined events both re-evaluate eligibility, covering outbox ordering and retry cases.
- Qualification remains durable after a member leaves. The unique team constraint and duplicate-save recovery ensure concurrent evaluations do not create another reward trigger.
- Migration: `20261231234223_AddSquadPromoQualification`.
- `dotnet test tests/Malabak.UnitTests/Malabak.UnitTests.csproj --no-build --no-restore` — passed, 1,873 passed and 1 skipped.
- `dotnet test tests/Malabak.IntegrationTests/Malabak.IntegrationTests.csproj --no-build --no-restore --filter 'FullyQualifiedName~TeamMembershipConcurrencyIntegrationTests|FullyQualifiedName~SquadPromoCampaignIntegrationTests'` — passed, 7 tests. The PostgreSQL race test confirmed one qualification row and one qualification outbox event across eight concurrent evaluations.
- `dotnet build Malabak.sln --no-restore -warnaserror` — passed with 0 warnings and 0 errors.
- `dotnet format Malabak.sln --verify-no-changes --no-restore` — passed with no formatting/analyzer findings. Targeted format verification for all changed backend/test files also passed.
- `git diff --check` — passed.
