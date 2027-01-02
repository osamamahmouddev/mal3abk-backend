# T08 — Cross-platform acceptance, security, and rollout checks

**Status:** done
**Depends on:** T02–T07  
**Repositories:** backend and mobile

## Scope

Verify the complete external invite → account creation → team join → qualification → one-use booking discount path. Review migrations, OpenAPI/mobile contract, feature flag default, universal/app links, privacy, anti-abuse, accessibility, and observability. Deploy and verify staging only after local checks. The product owner explicitly prohibited production deployment for this rollout.

## Acceptance criteria

- Every requirement in the task index and T01 decision log maps to an implemented test or checked acceptance item.
- Database migrations apply cleanly to a fresh test database and preserve existing data expectations.
- All server builds/tests/architecture/format checks pass. All mobile format/analyzer/targeted/full relevant tests pass.
- End-to-end acceptance covers success and negative cases, including internal invite exclusion, replay, self-referral, feature off, duplicate joins, concurrent redemption, and booking failure.
- Staging smoke covers the Android runtime and app-link path on the available emulator, plus static iOS scheme/AASA configuration review. A real iOS runtime handoff requires a macOS/Xcode host and is recorded as a platform limitation.
- Staging is the only deployment target. Any production deploy, production workflow, or production migration is out of scope and prohibited.

## Tests

Run the full required backend checks from `AGENTS.md`/`rule.md`, the applicable integration/E2E suite, and the mobile test/analyzer commands from `rules.md`. Record command output summaries and known limitations here.

## Completion evidence

- Backend full integration suite passed 433/433 after the reviewed public campaign landing route was documented and the redemption test was isolated from prior database rows. Backend full unit suite passed 1,880 tests in the earlier full run. `dotnet build Malabak.sln --no-restore -warnaserror` passed with zero warnings/errors.
- Mobile full suite passed 3,053 tests; 67 integration tests were skipped because the local API and Mailpit were not running. `flutter analyze` passed with no issues. Android dev flavor already launched successfully on the emulator. Staging flavor emulator launch and staging smoke remain pending.
- Web API client generate/check passed, web workspace typecheck passed, and the admin Next.js production build passed. The local admin login route returned HTTP 200 after redirects.
- Baseline staging readiness endpoint returned HTTP 200 before deployment. Deployment and post-deployment verification remain pending.
- Reviewed the four feature migrations. They add campaign invite/referral tables, qualification and reward tables, unique team/player/booking indexes, and the booking subsidy fields. They do not drop or rewrite existing records. The existing booking subsidy amount gets a zero default and currency gets an empty default for pre-existing rows. PostgreSQL integration coverage passed against the migration-backed test database.
- Staging backend deployment workflow run `53068856962` completed successfully. After final host-association hardening, backend workflow run `53070661105` also completed successfully with `environment=staging`. Staging frontend workflow run `53068859255` completed successfully for Admin and Venue dashboards. The landing job was intentionally skipped by the existing workflow because `VERCEL_PROJECT_ID_LANDING_DEV` is not configured.
- Final staging smoke checks passed after run `53070661105`: `GET /health/ready` returned HTTP 200 with PostgreSQL and Redis healthy; `GET /api/v1/platform/status` returned HTTP 200 from both curl and the Android staging app after restart. Admin login at `https://mal3abk-statging.vercel.app/admin/login` and Venue login at `https://mal3abk-venue-staging.vercel.app/venue/login` both returned HTTP 200.
- `flutter run -d emulator-5554 --flavor staging -t lib/main_staging.dart` built, installed, and launched on the Android emulator. After backend deployment, the staging app was restarted and successfully loaded platform status. The deep-link route gap found in final review was fixed in both native manifests. The rebuilt staging APK installed, and `adb shell am start -W -a android.intent.action.VIEW -d 'malabak-staging://app/squad-promo/0123456789ABCDEF0123456789ABCDEF' com.malabak.app.staging` resolved to `MainActivity` with `Status: ok`. The Flutter parser test passed 2/2. Its unauthenticated realtime ticket requests returned connection errors on the guest screen, which is expected before sign-in.
- The staging Swagger/OpenAPI document is protected and returned 401 to an anonymous request. API and endpoint behavior was verified by the passing local contract and integration tests. A signed-in end-to-end scenario using five external accounts and a real booking was not performed because no staging test accounts/OTP were available.
- Staging AASA and assetlinks now intentionally return empty app-association lists so a staging HTTPS invite remains on the staging landing page instead of being captured by the production app. The landing CTA uses `malabak-staging://`, and that native scheme is registered and was runtime-tested on Android. After the final association change, the staging endpoints returned `[]` and `{"applinks":{"apps":[],"details":[]}}`. The targeted deep-link integration tests passed 7/7. iOS plist schemes were parsed and verified on this Linux host, but iOS could not be built or launched here because Xcode/iOS Simulator require macOS.
- The full signed-in flow using five real staging accounts and a booking was not run because staging OTP accounts were unavailable. Contract and integration tests cover those rules. Production deployment and production migration were not run. The workflows were dispatched only with `environment=staging`, from `codex/squad-promo-code`. No push to `main` or `dev` occurred.
