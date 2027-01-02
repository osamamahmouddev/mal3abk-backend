# Team Stories and Team-to-Team Following

## Product contract

- Stories belong to a team, contain one image, and are visible for 24 hours from server creation time.
- Only a team captain or vice-captain can publish or remove a story. Any signed-in player can view active stories for public teams.
- A player follows a team once. The backend records a team-to-team follow from every active team the player belongs to, excluding the target team itself. Self-follow is rejected and duplicate follows are idempotent.
- Team profiles show the teams' active story and the number of completed, official matches between the viewed team and the selected source team.
- Media is validated and served through the existing private media pipeline. Expired stories stop being served immediately and their media is cleaned up asynchronously.

## Tasks

| ID | Task | Status | Verification |
|---|---|---|---|
| T01 | Confirm media policy and story/follow behavior | done | Images only, captain/vice-captain publishing, and follow from all active player teams |
| T02 | Add team story and follow persistence with reversible migration | done | EF model and migration included; domain tests cover self-follow and the exact 24-hour boundary |
| T03 | Add authenticated team story/follow APIs and head-to-head query | done | Authenticated endpoints, leadership checks, expiring private media URLs, and confirmed-match count query compile cleanly |
| T04 | Add Flutter Retrofit models, repository, and Cubit flows | done | Flutter analyzer and model/Cubit tests pass |
| T05 | Add team-profile story row/viewer and team-follow experience | done | Team profile story strip, full-screen viewer, captain/vice publish/delete, follow/unfollow, and followed-team match counts are implemented |
| T06 | Run full mobile/backend validation and document rollout | done | Flutter team-feature analysis and focused model/Cubit/widget tests; .NET 10 solution build and format; social domain and endpoint integration tests |

## Decisions

- The backend security policy currently permits JPEG, PNG, WebP, and PDF uploads. Video requires a security-policy and media-pipeline update before implementation.
- Team follow is stored from every active team the player belongs to, not to the player account.
- Story media should become unavailable as soon as its 24-hour expiry is reached. Blob cleanup may run after that cutoff.
- The database migrations are prepared but have not been applied to staging or production. No deployment was requested in this feature turn.
