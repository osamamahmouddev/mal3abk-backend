# T08 — Cross-platform acceptance, security, and rollout checks

**Status:** in_progress  
**Depends on:** T02–T07  
**Repositories:** backend and mobile

## Scope

Verify the complete external invite → account creation → team join → qualification → one-use booking discount path. Review migrations, OpenAPI/mobile contract, feature flag default, universal/app links, privacy, anti-abuse, accessibility, and observability. Deploy and verify staging only after local checks. The product owner explicitly prohibited production deployment for this rollout.

## Acceptance criteria

- Every requirement in the task index and T01 decision log maps to an implemented test or checked acceptance item.
- Database migrations apply cleanly to a fresh test database and preserve existing data expectations.
- All server builds/tests/architecture/format checks pass. All mobile format/analyzer/targeted/full relevant tests pass.
- End-to-end acceptance covers success and negative cases, including internal invite exclusion, replay, self-referral, feature off, duplicate joins, concurrent redemption, and booking failure.
- Staging smoke checklist includes Arabic/English and Android/iOS app-link behavior for the selected attribution strategy.
- Staging is the only deployment target. Any production deploy, production workflow, or production migration is out of scope and prohibited.

## Tests

Run the full required backend checks from `AGENTS.md`/`rule.md`, the applicable integration/E2E suite, and the mobile test/analyzer commands from `rules.md`. Record command output summaries and known limitations here.

## Completion evidence

- Backend full integration suite passed 433/433 after the reviewed public campaign landing route was documented and the redemption test was isolated from prior database rows. Backend full unit suite passed 1,880 tests in the earlier full run. `dotnet build Malabak.sln --no-restore -warnaserror` passed with zero warnings/errors.
- Mobile full suite passed 3,053 tests; 67 integration tests were skipped because the local API and Mailpit were not running. `flutter analyze` passed with no issues. Android dev flavor already launched successfully on the emulator. Staging flavor emulator launch and staging smoke remain pending.
- Web API client generate/check passed, web workspace typecheck passed, and the admin Next.js production build passed. The local admin login route returned HTTP 200 after redirects.
- Baseline staging readiness endpoint returned HTTP 200 before deployment. Deployment and post-deployment verification remain pending.
- Production deployment and production migration have not been run and remain prohibited.

Add the remaining migration review, staging workflow/run, and smoke results before setting status to `done`.
