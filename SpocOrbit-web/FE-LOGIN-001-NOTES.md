# FE-LOGIN-001 — SpocOrbit SaaS Login Page (UI & authentication integration)

Route `/login`, rebuilt to match `25_SpocOrbit SaaS Login Experience.png`. Frontend only; no API or contract change.

## What changed

| Story section | Implementation |
|---|---|
| §3 Header / §11 Footer | `/login` moved under `PublicLayout` (`routes/AppRoutes.tsx`). `PublicHeader` highlights Login (`is-active`, `aria-current="page"`). No new header/footer. |
| §4 Layout | `LoginPage` → `.so-login-hero__grid`: card (left) + `LoginShowcase` (right); one column below 992px, card first. |
| §5 Form | Visible labels with required `*`, Mail / Lock icons, `PasswordField` toggle, `autocomplete="username"` / `current-password`, email trimmed, password untouched, `focusFirstError`, double-submit guard (ref + slice `loading`), "Signing in…" state. |
| §5.4 Remember me | Unchanged UTH-001 policy: stores the **email only** (`spocorbit.auth.rememberedEmail`). Session lifetime is the API cookie policy (no `rememberMe` on `LoginRequest`). |
| §5.5 / §7 | Links to existing `/forgot-password` (UTH-001) and `/register` (`TRIAL_PATH`). |
| §6 Social | `SocialButtons` stacked: Google, Microsoft, GitHub (GitHub restored on Login per this story). Buttons disable while a sign-in or redirect is in progress; re-enabled on back/forward-cache restore. `VITE_AUTH_PROVIDERS` (optional, e.g. `google,microsoft`) hides providers not configured on the API; unset = all three. |
| §6 OAuth errors | `?error=oauth_state` (cancelled / state mismatch), `oauth_provider`, `oauth_failed` → friendly messages (`loginErrors.ts`). |
| §8 Showcase | `LoginShowcase` + `LoginIllustration` (`public/marketing/login/login-hero.webp`, cropped 1:1 from the approved reference, 509×420, edges feathered, 29 KB) + three feature cards. |
| §9 Trust strip | `LoginTrustStrip`, light-purple panel, vertical separators on desktop, stacked < 768px. |
| §10 CTA | Reuses `FeatureFinalCta` with `Rocket` + `CtaGrowthArt`; links to registration. |
| §12 Errors | `login` thunk now uses `loginErrorMessage` (401 invalid, 400/422 check input, 403/423 blocked, 429 rate-limited, network, generic). Never shows raw server/axios text or whether the email exists. |
| §12.7 Return URL | `safeReturnPath` keeps path + query + hash from `ProtectedRoute` state; rejects `//host`, `/\host`, absolute URLs and auth pages. |
| §12.8 Signed-in visitors | `LoginPage` renders `<Navigate>` to the return path or `/dashboard`. `authSlice` clears the session on `logout.pending` so sign-out can land on `/login` immediately. |

## Backend facts / decisions (from the approved analysis)
- Locked/disabled accounts: the API has no such state; login returns 401 only. 403/423 messages are in place for when it does.
- Unverified email: sign-in is allowed (AUTH-002 "pending"); the existing verification banner/dialog handles it.
- OAuth callback always redirects to `/` (not the return URL). Needs a backend `returnUrl` allow-list — not in this story.
- No endpoint lists configured providers → `VITE_AUTH_PROVIDERS` flag (declared in `vite-env.d.ts`; `.env.example` not changed per story rules).

## Open items
- [ ] Design: the illustration is cropped from the 1024px reference (1× only, slightly soft on high-DPI screens). Replace `login-hero.webp` with the 2× / SVG source when supplied — same file name, no code change.
- [ ] Ops: set `VITE_AUTH_PROVIDERS` per environment if any provider is not configured; add it to `.env.example`.
- [ ] BE: `returnUrl` on `/v1/auth/external/{provider}/start`; lockout/disabled states.
- [ ] PR: desktop + mobile screenshots and pixel comparison against the reference.
