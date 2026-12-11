# ADR 0010: Venue Roles May Participate in Teams

- **Status:** Accepted
- **Date:** 2026-12-11
- **Context:**
  Venue owners and venue staff use the same mobile account as football players, but the role-permission map only granted `teams.participate` to `Player`. As a result, a valid venue account could not join a team or use community team features.

- **Decision:**
  Grant `teams.participate` to `VenueOwner` and `VenueStaff` in addition to their existing permissions. Keep venue-management permissions and team participation separate; this change does not grant booking, admin, or cross-venue permissions.

- **Alternatives Considered:**
  - Adding a second `Player` role to every venue account: rejected because it duplicates role state and complicates account provisioning.
  - Allowing the client to bypass the authorization policy: rejected because authorization must remain server-side.

- **Consequences:**
  Venue accounts can join teams and use community endpoints. Existing venue-management and admin authorization boundaries remain unchanged, and the behavior is covered by authorization tests.
