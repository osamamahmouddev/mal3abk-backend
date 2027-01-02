# T09 — Close the gaps found in the owner review

**Status:** done  
**Depends on:** T01–T08  
**Repositories:** backend and mobile

## Why

The owner's request was checked line by line against `dev` after T08. The eligibility, reward and redemption rules are
correct, but the journey cannot be completed by a real player:

| # | Request | Found in `dev` | Change |
|---|---|---|---|
| 1 | Invite people from outside the app | Sharing always fails: the share plugin rejects a link and a text sent together | Share one text that contains the link; add the missing copy action |
| 2 | The invite code brings the new player into the team | The link only attributes the account. Nothing shows the team or joins it, so the four external members are never reached | The campaign code opens the existing join screen: the player sees the team and confirms |
| 3 | The player downloads the app first | The landing page has no store links, and the code is lost if the app is closed before sign-up | Store links and steps on the page; the code is kept on the device until sign-in |
| 4 | Count only players who came from outside | Correct | More tests |
| 5 | 15% off the next booking | Applied only to bookings opened from a match | Offered on ordinary bookings too |
| 6 | Last item of Profile with the rotating light | A plain row in the middle of Profile | A card at the end of Profile with the Home card's light |

## Decisions

- **Joining.** T02 said the campaign code gives no team access. The owner asked for a code that people use to enter the
  team, so a campaign code now works like the team's shared invite code in `GET /teams/invitations/{code}` and
  `POST /teams/invitations/accept`. It never joins by itself: the player is signed in, sees the team and confirms.
  The roster limit, the five-teams limit, suspension and the block on removed players all still apply. A code stops
  working when it is revoked, when its creator leaves the team, or when the referrals flag is off.
- **Counting is unchanged.** Only an account created with the campaign code is attributed. An existing player can join
  through the link but is never counted, and the join screen says so.
- **One link per member.** Asking for an invite again returns the member's active link instead of adding a new one.
- **Ordinary bookings.** A member's next booking uses the reward by default. The review screen names the team, says the
  reward is used once and is not returned after a cancellation, and lets the player switch it off. Leaving it on is what
  associates the booking with the team (T01, decision 1). The server still decides eligibility and price.

## Acceptance criteria

- A new player can go from the shared link to being a counted team member without typing a code.
- A guest who opens the link is asked to sign in and comes back to the same team.
- Internal invites, existing accounts, revoked links and links of departed members never count or never open the team.
- A reward that became unavailable falls back to the normal price instead of blocking the booking.
- New screens and states pass in Arabic, English, dark mode, small screens and large text.
