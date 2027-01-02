# T04 — Issue and expose the one-time squad reward

**Status:** done  
**Depends on:** T03 and T01 redeemer decision  
**Repositories:** `mal3abk-backend`

## Scope

Create a durable reward entitlement after qualification, visible only to authorized team members. Bind it to the qualifying team, 15% rate, and one-use limit. Expose a safe player-facing status API. Make issuance idempotent and auditable. Do not trust client-supplied percent, team ownership, or eligibility.

## Acceptance criteria

- Exactly one entitlement is issued for a qualifying team.
- Only the T01-approved redeemer(s) can view/use it.
- Status makes eligibility, available/consumed state, and understandable reason visible without leaking referral PII.
- Concurrent issuance cannot create duplicate entitlements.
- Disabled referrals blocks new issuance/use while preserving accurate historical status.

## Tests

- Unit tests for entitlement lifecycle, authorization policy, duplicate issuance, and flag behavior.
- PostgreSQL/API integration tests for visibility by captain/member/non-member, idempotency, and feature-flag changes.
- Audit records avoid invite secrets and personal data.

## Completion evidence

- Added a durable, team-unique 15% reward entitlement tied to the qualification. Issuance is idempotent and writes a safe system audit record without referral names or invitation codes. The entitlement model includes the one-booking consume transition for T05 to use.
- Added the authenticated `GET /api/v1/teams/{teamId}/squad-promo/status` endpoint. Only an active team member can view it. It reports aggregate progress and states `in_progress`, `issuing`, `available`, `consumed`, or `feature_disabled`, with no referred-player PII.
- Feature-off responses preserve whether the team already qualified and whether the reward was consumed, while preventing redemption. New qualifications are prevented in T03 when the referrals feature is off.
- Migration: `20270101000712_AddSquadPromoReward`.
- `dotnet test tests/Malabak.UnitTests/Malabak.UnitTests.csproj --no-build --no-restore --filter 'FullyQualifiedName~SquadPromoRewardTests'` — passed, 5 tests.
- `dotnet test tests/Malabak.IntegrationTests/Malabak.IntegrationTests.csproj --no-restore --filter 'FullyQualifiedName~SquadPromoCampaignIntegrationTests|FullyQualifiedName~DeepLinkEndpointsTests|FullyQualifiedName~OpenApiContractIntegrationTests'` — passed, 10 tests, including authenticated-status denial for anonymous requests, active member/non-member visibility, idempotent issuance, and feature disable behavior against PostgreSQL/API test infrastructure.
- `dotnet build Malabak.sln --no-restore -warnaserror` — passed with 0 warnings and 0 errors.
- `pnpm --dir web/packages/api-client generate && pnpm --dir web/packages/api-client check` — passed.
- Targeted `dotnet format ... --verify-no-changes --no-restore` passed for all changed backend and test files.
- `git diff --check` — passed.
