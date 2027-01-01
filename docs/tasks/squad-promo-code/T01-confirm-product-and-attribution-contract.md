# T01 — Confirm product rules and attribution contract

**Status:** done  
**Repositories:** documentation only (`mal3abk-backend/docs/tasks`)

## Confirmed requirements

- A qualifying squad has five active members total, captain included.
- Qualification specifically requires one captain plus four new accounts coming through an external invitation link.
- An in-app team invitation or team join code must not count as an external referral.
- The reward is one 15% discount for one booking for the team.
- The backend owns all checks and final discount math.

## Decisions still needed

None. The product owner confirmed both decisions below.

## Confirmed decisions

1. **Redeemer and booking scope:** any active member of the qualifying team may use the team's one-use reward for a booking associated with that same team. The reward is team-bound, not captain-bound, and cannot be applied to an unrelated personal/team booking. The backend must validate active membership and consume the reward atomically with booking creation.
2. **Referral attribution:** a newly registered account is attributed when it opens the external campaign URL, including when the app was already installed. This is an explicit link-open attribution rule, not proof that the app was installed from the store. If a user visits the URL before installing, they must open that same campaign URL again after installation so the app can receive the campaign reference. No deferred-attribution vendor/SDK is approved or required by this rule.
3. **Referral qualification:** the attributed account must join the same team and be an active member when qualification is evaluated. Merely opening the link or registering does not add a team member or complete the squad.

## Acceptance criteria

- Decisions and edge-case semantics are recorded above before dependent implementation.
- Attribution expiry, duplicate/self-referral prevention, and non-joining accounts are covered by T02/T03 implementation criteria and tests.
- Verify compatibility with current team membership and booking-pricing ownership rules.
- No production code or schema changes in this task.

## Verification

- Review the current team invite/deep-link, account creation, pricing/booking, feature-flag, and security flows against `AGENTS.md`, `SECURITY.md`, `rule.md`, and `docs/PRD.md`.
- A second pass checks the resulting contract against every confirmed user requirement and the T02–T08 acceptance criteria.

## Evidence / decision log

- Current Team aggregate creates an active captain membership at team creation.
- Existing 6-character team invite/join flow is distinct from a campaign referral link.
- Booking quote and create flows are server-owned and the shared `PricingService` is the authoritative price calculator.
- The existing `referrals` feature flag is available. It must gate the new functionality on the server.
- Product owner confirmation received 2027-01-01: any active squad member can redeem the one-use discount for a booking associated with the same team.
- Product owner confirmation received 2027-01-01: count a newly registered account when it opens the external campaign URL, even if the app was already installed. Store-install proof is not required.
- Reviewed `AGENTS.md`, `SECURITY.md`, `rule.md`, `docs/PRD.md`, team aggregate, current link endpoint, shared pricing contract, and feature-flag definitions. The plan keeps ordinary team invite links isolated, leaves all authorization/pricing to the server, and retains the referrals flag.
- Verification: checked all confirmed requirements against the task index and T02–T08 acceptance criteria. No code or database changes belong to T01.
