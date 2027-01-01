# T02 — Build secure external campaign invitation and attribution

**Status:** done  
**Depends on:** T01  
**Repository:** `mal3abk-backend`

## Scope

Create a campaign-specific public invite code and server-side attribution record. Preserve existing team invites unchanged. Implement the T01-confirmed link-open contract: the campaign URL opens the app through its supported app/universal link; if a user installs afterward, the landing page instructs them to open the same link again. No vendor SDK or claim that the store install itself was proven. The mobile app will carry the campaign code into account creation in T06, while this task adds the API contract and persists attribution only when the server confirms a newly-created account. The code can be used by multiple new accounts and is revocable; each account may be attributed once. It is a public campaign identifier and grants no access to a team or reward by itself. Gate create/resolve/record operations with the referrals flag.

## Acceptance criteria

- A campaign invite is bound to the team of the active member who issued it and cannot be used to attribute a different team.
- Ordinary in-app team invites and join codes cannot create a qualifying campaign attribution.
- Malformed, revoked, self-owned, duplicate, or disabled-feature claims fail safely. The product contract has no time-based expiry; revocation is supported.
- The backend accepts the campaign code on both player authentication/registration routes and emits a durable Identity outbox event only when the server creates a new account. T06 owns app-link capture and passing the code from the app.
- Link-open attribution is clearly distinguished from install-source proof in UI/API copy and telemetry.
- Public landing and app handoff preserve the campaign reference without exposing PII.
- Rate limiting and audit-safe operational signals follow `SECURITY.md`.

## Tests

- Unit tests cover code validation, feature flag, active membership, revocation, self-referral, account uniqueness, auth request shape, and atomic outbox event creation.
- PostgreSQL/API integration checks cover migration application, eight concurrent attribution attempts producing exactly one record, public App Store/Android association paths, and anonymous create denial.
- OpenAPI contract test and generated TypeScript API client check both pass.

## Completion evidence

- Migration: `20261231231936_AddSquadPromoAttribution` (applied by the PostgreSQL integration test).
- `/tmp/dotnet10/dotnet test tests/Malabak.UnitTests/Malabak.UnitTests.csproj --no-restore` — 1,864 passed, 1 skipped, 0 failed.
- `/tmp/dotnet10/dotnet test tests/Malabak.IntegrationTests/Malabak.IntegrationTests.csproj --no-restore --filter 'FullyQualifiedName~SquadPromoCampaignIntegrationTests|FullyQualifiedName~DeepLinkEndpointsTests'` — 6 passed, 0 failed.
- `/tmp/dotnet10/dotnet test tests/Malabak.IntegrationTests/Malabak.IntegrationTests.csproj --no-restore --filter 'FullyQualifiedName~OpenApiContractIntegrationTests'` — 1 passed, 0 failed.
- `/tmp/dotnet10/dotnet build Malabak.sln --no-restore -warnaserror` — succeeded, 0 warnings, 0 errors.
- `dotnet format Malabak.sln --verify-no-changes --no-restore` — passed.
- `pnpm --dir web/packages/api-client generate && pnpm --dir web/packages/api-client check` — passed.
