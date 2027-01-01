# T06 — Add the squad-promo mobile journey from Profile

**Status:** done  
**Depends on:** T02, T04  
**Repository:** `Mal3abk-mobile`

## Scope

Add an entry at the end of the Profile experience and a localized Squad Promo Code screen. Show team progress, who has joined in privacy-safe form, reward qualification/state, and share/copy campaign invite actions. Use the repository's established Cubit/Freezed, use-case/repository, Retrofit/JSON serializable, `ApiResult`, DI, centralized route, `hSpace`/`vSpace`, and Arabic/English localization conventions. Reuse an existing focus animation component where appropriate rather than introducing a parallel design/dependency.

## Acceptance criteria

- Empty, loading, success, expired/unavailable, and API-error states are accessible and localized.
- Sharing uses the campaign URL and does not accidentally share the ordinary team invite code.
- UI cannot mark a referral or reward as qualified locally.
- Layout works in Arabic RTL and English LTR and respects existing profile navigation.

## Tests

- Unit tests for use-case/repository response mapping.
- Cubit state-transition tests for load, refresh, share error, and server validation errors.
- Widget tests for profile entry and screen states in Arabic/English, including accessibility labels and overflow.
- Run formatter, analyzer, and targeted Flutter tests.

## Completion evidence

- Added the localized Profile entry, server-driven team progress/eligibility, separate campaign invite creation and sharing, and external link capture for supported app and campaign-web links. Authentication forwards the pending campaign code to Firebase and OTP registration. Normal in-app team invitations remain separate.
- Added visible failure feedback when native sharing fails. Arabic/English labels and guidance distinguish external campaign invitations from ordinary team invites.
- Android native filters now accept the campaign path for both the production App Link host and flavor-specific custom schemes. iOS URL types now register the production, dev, and staging custom schemes used by public landing pages.
- `dart run easy_localization:generate -S assets/translations -O lib/core/localization/generated -o codegen_loader.g.dart` and formatting the generated loader — completed after adding the final localized copy; both locale loader parity tests now pass.
- `flutter analyze` — passed with no issues after final feature and generated-code changes.
- `flutter test --reporter failures-only` — full suite passed, 3,053 passed and 67 skipped. The skips are existing integration tests that require a running local API or Mailpit, which were unavailable.
- `flutter test test/features/auth/presentation/cubit/verify_otp_cubit_test.dart test/features/auth/presentation/cubit/firebase_phone_sign_in_test.dart test/features/auth/domain/use_cases/verify_otp_use_case_test.dart` — passed as part of the targeted authentication/booking regression run.
- `flutter run -d emulator-5554 --flavor dev -t lib/main_dev.dart` — built, installed, and launched on the Android emulator. The plain no-flavor invocation cannot select one of this repository's flavor entry points, so the `dev` flavor was used for local validation.
- `git diff --check` — passed.
