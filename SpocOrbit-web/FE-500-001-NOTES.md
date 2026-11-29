# FE-500-001 — SpocOrbit 500 Server Error page

## What shipped
- `features/servererror/ServerErrorPage` (named export, reusable) with `ServerErrorHero`, `ServerErrorCards` and `serverErrorContent.ts`.
  - `variant="public"`: hero, 4 cards, 2 buttons, final CTA. The header and footer come from `PublicLayout`.
  - `variant="app"`: the same content inside `AppShell`, with no CTA.
- **Route:** `/server-error` (`SERVER_ERROR_PATH` in `components/publicNav.ts`), titled "Server Error · SpocOrbit".
- **Error handling:**
  - `ErrorBoundary` gained optional `fallback` and `resetKey` props.
  - `PublicLayout` and `AppShell` wrap their `<Outlet/>` with it, keyed by pathname. A crashing page shows the 500 page in place, and navigating away clears it.
  - The App-level boundary (outside the router) is unchanged and remains the last resort.
- **Icon:** `CloudCheck` added to `components/icons.tsx` for the CTA.

## Decisions (agreed at analysis)
- **Trigger:** render errors (route boundaries) plus the `/server-error` route only.
  - API 5xx responses keep each page's inline `Alert`; `api/client.ts` is untouched.
  - 401/403/404 behaviour is unchanged.
- **Statuses that count as "server error" for the follow-up API story:** 500, 502, 503, 504.
  - The backend `ExceptionMiddleware` already maps unhandled exceptions to 500 with the generic "An unexpected error occurred.". It maps `ExternalServiceException` to 502 and `ServiceBusyException` to 503.
  - 402/409/412/422/428/429 and network errors are excluded.
- **Independent of FE-404-001:** this page uses its own `so-500-*` styles and does not modify the 404 files. The card row could become a shared component later.

## Retry
- **Boundary:** `retry()` re-renders the failed route, so its GET effects re-run. Nothing is re-submitted, and there is never an automatic retry.
  - If the page throws again, the page stays put and the `role="status"` region shows a generic "still having trouble" message.
  - A successful retry restores the page. No success message is shown.
- **`/server-error` route:** retry goes back to `?from=`. Only an app path that starts with `/` (not `//`) is accepted. Otherwise it reloads.
- **One shared handler:** the card arrow and the primary button share a handler guarded by a ref. While it runs, both are disabled with `aria-busy`, and the primary label reads "Retrying…".
- Error messages and stacks are never rendered.

## Asset
- `public/marketing/servererror/server-error-hero.webp` (760×364) is cropped from the approved 1024px reference, box (132,100)–(892,464).
- It is soft on high-DPI screens. Replace it with the designer's source at the same path and keep the aspect ratio, or update `width`/`height` in `serverErrorContent.ts`.

## Not done / follow-ups
- Full-page 500 for API 5xx responses: this needs a per-page opt-in, which is its own story.
- A crash inside `PublicHeader`/`AppShell` chrome still shows the generic App-level card.
- `/server-error` has no `noindex` meta, because there is no head-management library.
