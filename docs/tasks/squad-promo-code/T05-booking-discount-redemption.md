# T05 — Apply the 15% reward safely to one booking

**Status:** done  
**Depends on:** T04 and T01 redeemer decision  
**Repository:** `mal3abk-backend`

## Scope

Integrate the squad reward into the existing authoritative booking quote and create flow. Apply 15% once to one eligible booking, persist the discount and price snapshot, and atomically consume the entitlement with booking creation so retries/concurrent requests cannot spend it twice.

## Acceptance criteria

- Server recalculates the booking price and validates team membership/entitlement at quote and create time.
- Client cannot set the discount rate, amount, target team, or entitlement status.
- Repeated/concurrent booking requests consume at most one use.
- Existing venue price rules and other discounts follow a documented precedence rule without exceeding the quoted price.
- Invalid, expired/consumed, unauthorized, or feature-disabled use returns stable errors and leaves booking/reward state consistent.
- Booking receipt/API snapshots clearly identify the discount and final total.

## Tests

- `PricingService` unit tests for 15%, rounding, boundaries, rule precedence, and no-discount regression.
- PostgreSQL booking integration tests for atomic consume/create, retry idempotency, failure rollback, and concurrency.
- Existing booking/payment lifecycle regression tests.

## Implementation notes

- The authoritative quote calculator lives in Venues, the booking hold transaction lives in Booking, and the team entitlement lives in Teams. Keep those boundaries behind shared contracts.
- The one-time use must be protected by a unique booking-side redemption record written in the same transaction as the booking hold. Synchronize the team reward's visible consumed state from a durable event, while checking booking-side redemption state to close the eventual-consistency window.
- The discount is funded by the platform. The venue keeps its ordinary settlement, so platform subsidy is added proportionally to amounts retained after refunds and is exposed in payout reporting. Commission remains the amount fixed in the original quote.
- A successfully created booking consumes the team reward immediately. Cancellation, rejection, or hold expiry does not restore it. Redemption and booking creation share the booking database transaction. The booking redemption ledger is authoritative if the Teams consumed-state event is still pending.
- The promotion is applied after existing venue pricing/discount rules. Its 15% is rounded to two decimals away from zero, and the deposit is recalculated on the reduced total under the current venue policy while respecting the platform commission floor.

## Completion evidence

- Added the booking-owned, unique team redemption ledger and `PlatformPromoSubsidy` money field. Redemption is inserted in the same Booking transaction as successful booking creation. The Teams reward view also consults this ledger while the consumed event is pending.
- Quote validation checks active team membership and the team reward through the shared contract, applies the 15% platform-funded discount after venue pricing, and returns the reduced price/deposit in the signed quote snapshot. Booking responses identify the team and discount.
- Payout settlement adds the platform subsidy proportionally to retained amounts after refunds, leaving the venue's ordinary settlement intact.
- Migration: `20270101003455_AddSquadPromoBookingRedemptions`.
- `dotnet build Malabak.sln --no-restore -warnaserror` — passed, 0 warnings and 0 errors.
- `dotnet test tests/Malabak.UnitTests/Malabak.UnitTests.csproj --no-build --no-restore --filter 'FullyQualifiedName~SquadPromoRewardTests|FullyQualifiedName~BookingQuoteTests|FullyQualifiedName~VenuePayoutTests|FullyQualifiedName~SquadPromoCampaignServiceTests|FullyQualifiedName~SquadPromoQualificationTests|FullyQualifiedName~SquadPromoInviteCodeTests|FullyQualifiedName~SquadPromoAccountAttributionOutboxTests'` — passed, 48 tests.
- `dotnet test tests/Malabak.IntegrationTests/Malabak.IntegrationTests.csproj --no-restore --filter 'FullyQualifiedName~SquadPromoBookingRedemptionIntegrationTests|FullyQualifiedName~SquadPromoCampaignIntegrationTests|FullyQualifiedName~DeepLinkEndpointsTests|FullyQualifiedName~OpenApiContractIntegrationTests'` — passed, 11 tests including PostgreSQL booking redemption and OpenAPI checks.
- `pnpm --dir web/packages/api-client generate && pnpm --dir web/packages/api-client check` — passed.
- `git diff --check` — passed.
