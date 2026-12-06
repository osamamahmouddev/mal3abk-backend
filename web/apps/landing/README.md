# Malabak Landing Page (`@malabak/landing`)

The public marketing page for **ملعبك**: one Arabic (RTL) page for players and venue owners, built from the `Landing` / `LandingMobile` artboards in the design file.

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
| Hero + app mockup | — | App Store / Google Play buttons open the live app listings |
| How it works | `#how` | 3 steps |
| Before / after, features | — | |
| Teams & challenges | `#teams` | Ranking and challenge mockups |
| For venue owners + plans | `#venues` | Dashboard mockup, monthly / yearly toggle, plan cards |
| FAQ | `#faq` | Also emitted as `FAQPage` structured data for search engines |
| Download + venue signup | `#join` | Live app download buttons and direct venue dashboard signup |

## Files

```
src/
├─ app/
│  ├─ layout.tsx        # <html lang="ar" dir="rtl">, font (next/font), SEO metadata
│  ├─ page.tsx          # the whole page (server component) + phone mockup
│  └─ globals.css       # design styles, incl. the mobile breakpoint (≤ 900px)
└─ components/
   ├─ LandingState.tsx  # shared client state: choosing a plan switches the join form to "venue"
   ├─ Plans.tsx         # plan cards + monthly/yearly toggle (client)
   ├─ Faq.tsx           # accordion (client)
   ├─ faqItems.ts       # FAQ content — used by the accordion and the structured data
   └─ JoinForm.tsx      # legacy waitlist form (client)
```

## Not done yet

- **The legacy waitlist form is no longer mounted on the landing page.** The live page sends players to the app stores and venue owners to the dashboard.
- **Prices** are `[السعر]` placeholders, as in the design.
- **The app is live.** Store links open the published App Store and Google Play listings; venue owners can register through the dashboard.
