# FE-MNT-001 — SpocOrbit Maintenance Mode page

## What shipped (frontend)
- **Page:** `features/maintenance/MaintenancePage` at `/maintenance` (`MAINTENANCE_PATH` in `components/publicNav.ts`), inside `PublicLayout`, so it gets the shared header and footer.
  - Title: "Under Maintenance · SpocOrbit". A `noindex` robots meta tag is added.
  - Sections, in the reference's order: hero, two info cards, "What's Happening?", the two actions, the final CTA.
- **Routing:** `features/maintenance/MaintenanceGate` wraps `<Routes>` in `AppRoutes.tsx`.
  - It reads the status once on load and reacts to `MAINTENANCE_EVENT`.
  - While maintenance is active, any non-permitted route redirects to `/maintenance?from=<path>`.
- **API client:** `api/client.ts` dispatches `MAINTENANCE_EVENT` (`spocorbit:maintenance`, in `brand.events`) on a **503** with `errors.code = SYSTEM.MAINTENANCE`. Nothing else in the interceptor changed.
- **State:** `ui` slice gained `maintenance { info, status, error }` and a `checkSystemStatus` thunk. Its `condition` makes it single-flight app-wide.
- **API module:** `api/systemApi.ts` + `types/system.ts`.
- **Final CTA:** `FeatureFinalCta` gained an optional `unavailableNote` prop. When set, the CTA is an `aria-disabled` button and the note explains why. Existing callers are unaffected.

## Backend contract (SpocOrbit.Platform — required, not part of this UI change)
- `GET /api/v1/system/status`
  - Anonymous.
  - Returns `ApiResponse<{ maintenance: { active, startsAtUtc?, endsAtUtc?, timeZone?, message? }, serverTimeUtc }>`.
  - `timeZone` is an IANA name, e.g. `Asia/Kolkata`.
- `POST /api/v1/system/maintenance/subscribers` with body `{ email }`
  - Anonymous and rate-limited.
  - Returns 200 with an optional `payload.message`. It returns the **same** response for a new or a duplicate email, so it never reveals whether an email is already subscribed.
  - Returns 422 for an invalid email and 409 `SYSTEM.NOT_IN_MAINTENANCE` when maintenance is off.
- **Maintenance middleware:**
  - Config section `Maintenance:Enabled|StartsAtUtc|EndsAtUtc|TimeZone|Message`, read through `IOptionsMonitor`.
  - While enabled, returns 503 with `errors.code = SYSTEM.MAINTENANCE` and `Retry-After`.
  - It must allow `/health/*`, `/api/v1/ping`, `/api/v1/system/*`, `/api/v1/plans` and `/api/v1/billing/webhooks/*`.
- **Notifier:** a `MaintenanceNotifierWorker` sends the "we're back" email through `IEmailSender`.
- **Until these ship:**
  - The boot status check fails quietly, so normal routing is unchanged.
  - The page shows "Schedule to be confirmed".
  - Notify Me shows the backend error. It never shows a fake success.

## Access policy while maintenance is active
- **Allowed:**
  - `/maintenance`
  - Legal pages: privacy, terms, cookie and refund, plus their legacy redirects
  - `/security`, `/sitemap`, `/contact`
  - `/help` and `/help/*`
- **Redirected:** everything else, including the app, `/login`, `/register`, password and verification flows, and other marketing pages.
- **No loops:** `/maintenance` is never redirected, and the page itself never navigates on its own.
- **Coming back:** "Continue" appears only after the backend reports `active: false`. It goes to a safe `?from=` path (via the 500 page's `safeReturnPath`) or to `/`.
- **Start Free Trial:** unavailable until the backend reports `active: false`. After that it links to the existing registration flow.
- **Network failures** are never treated as "maintenance started" or "maintenance ended"; the last known state is kept.

## Decisions
- **Schedule formatting:** shown in the backend's zone. The label uses the en-US abbreviation, falls back to en-IN (which gives "IST"), and otherwise uses "GMT±x". The end day is repeated only when it differs from the start day.
- **No polling:** status is checked on load and on demand. The story only requires a configurable polling interval *if* polling is used, and this pass makes no config/env change. Add `VITE_MAINTENANCE_POLL_MS` together with a `visibilitychange` pause if polling is wanted later.
- **Duplicate subscriptions:**
  - The backend de-duplicates.
  - The dialog remembers a confirmed registration in `sessionStorage` (`spocorbit:maintenance-notify`, wrapped in try/catch) and shows the confirmation again instead of the form.

## Asset
- `public/marketing/maintenance/maintenance-hero.webp` (880×400) is cropped from the approved 1024px reference, box (70,70)–(950,470).
- It is soft on high-DPI screens. Replace it with the designer's source at the same path and keep the aspect ratio, or update `width`/`height` in `maintenanceContent.ts`.

## Not done / unrelated gaps (noted only)
- **Shared `PublicFooter`:** has no decorative growth-wave and uses the old Twitter bird rather than the X logo. Per the agreed scope it is reused unchanged.
- **Gateway outage:** if the whole API is unreachable (e.g. an infrastructure-level outage), the SPA can't detect maintenance. Serving `/maintenance` statically is a hosting rule.
- `FORBIDDEN_EVENT` still has no listener (pre-existing).
