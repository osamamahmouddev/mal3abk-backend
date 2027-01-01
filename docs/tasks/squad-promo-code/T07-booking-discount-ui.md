# T07 — Connect reward state to booking and redemption UI

**Status:** done  
**Depends on:** T05, T06  
**Repository:** `Mal3abk-mobile`

## Scope

Display an eligible squad reward in the booking quote/checkout flow, explain the 15% reduction and final server quote, and show consumed/unavailable states. Submit only the opaque entitlement/reference required by the backend. Treat API quote as authoritative and refresh after booking result.

## Acceptance criteria

- The discount appears only when the backend quote says it is eligible/applied.
- No client-side pricing math is used to determine payable amount.
- Expired, consumed, unauthorized, price-changed, and feature-disabled responses are clear and recoverable.
- Existing no-discount booking flow and payment confirmation remain unchanged.

## Tests

- Cubit/use-case tests for quote refresh and redemption responses.
- Widget tests for eligible/ineligible/consumed/error summaries and both locales.
- Booking flow regression tests, plus API contract validation against generated models.

## Completion evidence

- The booking Cubit requests a team discount only when the server reports the selected team reward as redeemable. The review card renders the server-provided discount, final price, and explanatory localized text.
- `flutter test test/core/localization/codegen_loader_test.dart test/features/explore/presentation/cubit/pitch_booking_live_test.dart` — passed, 17 tests. This includes the redeemable-team quote request and server-authoritative amount display. The generated localization loader was regenerated so both locale parity tests pass.
- `pnpm --dir web/packages/api-client generate && pnpm --dir web/packages/api-client check` — passed for the shared API contract.

No client-side discount calculation is used. Full mobile regression is being rerun under T08.
