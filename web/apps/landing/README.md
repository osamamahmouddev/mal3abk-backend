# Malabak Landing Page (`@malabak/landing`)

The public bilingual marketing site for **ملعبك / Mal3abk**. Arabic is served at `/` and English at `/en`.

- **URL in development:** http://localhost:3002
- **Stack:** Next.js 15 (App Router), React 19, TypeScript, plain CSS (no Tailwind — keeps the page light)
- **Rendering:** fully static. The page is server-rendered at build time; only the interactive parts ship JavaScript.

## Run it

From the `web/` folder:

```bash
pnpm install                         # first time only
pnpm --filter @malabak/landing dev   # http://localhost:3002
```

Production build and preview:

```bash
pnpm --filter @malabak/landing build
pnpm --filter @malabak/landing start   # serves the build on http://localhost:3002
```

No pnpm? From the repo root: `npm --prefix web/apps/landing run dev`.

## What's on the page

| Section | Anchor | Notes |
|---|---|---|
| App download | Hero | Real app screenshot and supplied store badges linking to both stores |
| Booking steps | `#how` | Short explanation of finding and booking a pitch |
| Teams and challenges | `#teams` | Team-versus visual, local standings, tournament/prize messaging and the existing squad discount |
| Venue owners | `#venues` | Links to venue registration and pitch recommendation |
| Request a call | `#contact` | Saves the contact phone to the existing venue waitlist and CRM import flow |

## Files

```
src/
├─ app/
│  ├─ layout.tsx        # shared local IBM Plex Arabic font, metadata and app shell
│  ├─ page.tsx          # Arabic route and structured data
│  ├─ en/page.tsx       # English route
│  ├─ robots.ts         # crawler rules
│  ├─ sitemap.ts        # public route sitemap
│  └─ globals.css       # responsive design and reduced-motion styles
└─ components/
   └─ LandingPage.tsx   # shared Arabic/English landing experience and callback form
```

The callback form currently stores a mobile number through the existing public venue waitlist API. The backend waitlist contract does not currently accept a contact name.
