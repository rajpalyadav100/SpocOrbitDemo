# DG-OFF-001 / FE-OP-001 — Off-Page SEO foundation UI

**Scope:** navigation entry, protected route `/off-page-seo`, status API call, landing page and UI states. No backlink data, providers, import or analysis.

## Added
- `src/api/offPageApi.ts` (+ test), `src/types/offPage.ts`
- `src/features/offpage/OffPageSeoPage.tsx` (+ test), `lib.ts` (error classification)
- `.so-opseo` block in `src/styles/layout.scss`; `Crown` icon in `components/icons.tsx`
- Nav item (Monitoring, after On-Page SEO), route and title.

## Reused
`useSelectedWebsite`, `WebsiteGate`, `WebsiteSelector` (onpage), `PageHeader`, `Breadcrumbs`, `Card`, `Button`.

## Contract (from the backend OffPageController / OffPageStatusDto)
`GET /v1/websites/{id}/off-page/status` -> `{ websiteId, enabled, capabilities: string[] }`. No permissions field.
`enabled=false` or 402 -> upgrade state; 403 -> forbidden state; any other failure -> error + Retry. A failure is never treated as enabled.

## Decisions / gaps
- The mockup's "Explore Off-Page SEO" button and "No off-page data yet" state are NOT built: there is no destination and no data field in the contract.
- Forbidden is driven only by a 403 (no `permissions` field exists in the contract).
- Purple accent (`#6519ee`) is estimated from the screenshot.
- Direct-route protection is auth-only (`ProtectedRoute`) plus the in-page 402/403 states; no role guard exists in the repo.
- Pre-existing, not fixed: `navLinks.test.ts` expects On-Page SEO first (Websites is first); many `*.test.tsx` fail `tsc -b` on store typing.

# FE-UI-017 / FE-UI-018 (story numbers FE-UI-014 / FE-UI-015)
Story IDs were already used (Reports, Members), so these are renumbered. Only change so far: page accent colour switched from brand cyan-deep to the mockup purple in `.so-ntf` (Notification settings) and `.so-bill` (Plans & Billing). No JSX, state, API or copy changed. The remaining pixel comparison needs the Notification/Billing mockup images, which were not attached.
