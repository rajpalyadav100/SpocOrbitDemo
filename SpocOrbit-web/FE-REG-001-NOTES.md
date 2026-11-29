# FE-REG-001 — SpocOrbit Sign Up Page (UI & registration integration)

Route `/register`, rebuilt to match `26_SpocOrbit SaaS Signup Journey.png`. Frontend only; no API or contract change.
Same structure as FE-LOGIN-001 (`/login`).

## What changed

| Story section | Implementation |
|---|---|
| §3 Header / §12 Footer | `/register` moved under `PublicLayout` (`routes/AppRoutes.tsx`). `PublicHeader` highlights Start Free Trial on this page (`is-active`, `aria-current="page"`). No new header/footer. |
| §4 Layout | `RegisterPage` → `.so-login-hero__grid` + `.so-register-hero__grid`: card (left, 460px) + `RegisterShowcase` (right); one column below 992px, card first. |
| §5 Card header | "Create Account" chip, `h1` "Sign Up **Free**" (gradient `.so-login__accent`), approved description. |
| §5.2–5.5 Fields | `Field` with visible labels, `requiredMark` on Full Name / Work Email / Password, User / Mail / Buildings / Lock icons, story placeholders, `autocomplete` name / email / organization / new-password. Values trimmed (password never). Password: `PasswordField` (masked, eye toggle) + approved helper line linked by `aria-describedby`. |
| §5.6 Button | "Create Free Account" + new `UserPlus` icon; spinner + "Creating account…" while submitting; `useRef` guard + disabled button = one request. |
| §6 Social | `SocialButtons` stacked, new `dividerLabel="Or sign up with"` (default unchanged for Login); `configuredProviders()` (`VITE_AUTH_PROVIDERS`); disabled while registering; per-provider `aria-busy`. Same OAuth redirect (`/v1/auth/external/{provider}/start`). |
| §7 Sign In | Link to `/login`. |
| §8 Illustration | `RegisterIllustration` — `public/marketing/register/register-hero.webp`, cropped 1:1 from the reference (504×364, feathered edges, 22 KB). Decorative (`alt=""`). |
| §9 Growth Journey | `RegisterShowcase`: heading + 4 cards (Zap, ChartBarsUp, ShieldCheck, Rocket), reusing `.so-login-feature`. |
| §10 Benefits strip | `LoginTrustStrip` now takes optional `items` / `heading` / `id` (Login unchanged) — Gift, CreditCard, Headset. |
| §11 CTA | Reuses `FeatureFinalCta` + `CtaGrowthArt`; button goes to the registration route via `useTrialPath`. |
| §14 States | Field errors + `aria-invalid` + focus first error; 409 → "An account with this email already exists." with **Sign in** (email prefilled) and **reset your password** links; 400/422 → server field messages (codes hidden) or a generic "check details"; 429; network; generic. Form keeps values for retry. |
| §14.4 Success | AUTH-002 routing unchanged: pending → `/verify-email/sent`, verified → `/dashboard`. Email is never marked verified by the UI. |
| Signed-in visitors | Redirected to `/dashboard`. |
| Removed | AUTH-002 Confirm Password, Terms checkbox and side policy checklist (not in the approved design); their dead `.so-register*` SCSS. |

## Decisions (approved analysis)
- **Q1 Company optional:** the API requires `OrganizationName` (it names the owned workspace; empty → blank org, null → 500). When Company is empty the UI sends `"{Full name}'s Workspace"` (`workspaceNameFor`).
- **Q2 Password policy:** the UI enforces `PASSWORD_RULES` (min 8, upper, lower, digit, special; same as BE `PasswordPolicy`) and lists every unmet rule. **The API does not validate `RegisterRequest` at all** — see BE follow-up.
- **Q3 Limits:** full name 100, email 254, company 100 (validated on submit).
- **Q5 Helper copy:** approved text kept; precise rules appear in the error.
- **Q6 Duplicate email:** the API's 409 already discloses existence; message + links shown, nothing else.
- **Q7 OAuth errors:** the callback always redirects to `/login?error=…`, which already shows friendly messages.

## Open items
- [ ] BE: add `RegisterRequestValidator` (password policy, lengths 100/254/100, email format) and make `OrganizationName` optional server-side (default workspace name).
- [ ] BE: OAuth `returnUrl` so social sign-up errors can return to `/register`.
- [ ] Product: legal consent — the design has no Terms/Privacy line; confirm this is acceptable.
- [ ] Billing: confirm "no credit card required" matches the trial configuration (Q10).
- [ ] Design: replace `register-hero.webp` with the 2× source (same file name, no code change).
- [ ] PR: desktop + mobile screenshots and pixel comparison against the reference.
