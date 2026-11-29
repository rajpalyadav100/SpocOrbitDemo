# AUTH-002 (FE) — Email Verification Success page (`/email-verified`)

Design: `30_SpocOrbit Account Verified Success Page.png`.

## Where
| Piece | File |
|---|---|
| Page and states | `src/features/auth/EmailVerifiedSuccessPage.tsx` |
| Verified Email / Account Status / Verified On panel | `src/features/auth/EmailVerifiedDetails.tsx` (`formatVerifiedOn`) |
| Copy, image, cards, help, CTA | `src/features/auth/emailVerifiedContent.ts` |
| Styles | `src/styles/emailVerified.scss` |
| Illustration | `public/marketing/auth/email-verified-hero.webp` (752×346, cropped from the reference; replace it with the source asset at the same path and size) |
| Route | `AppRoutes.tsx`: inside `PublicLayout`, wrapped in `ProtectedRoute` |

Reused: `PublicLayout` (header and footer), `ProtectedRoute`, `refreshCurrentUser`, `AboutImage`, `ForgotHelpPanel` (new optional `secondary` action), `FeatureFinalCta` + `CtaGrowthArt`, `Alert`, icons.

## Contract (cross-repo, additive)
`UserProfile` / `AuthUser` gains `emailVerifiedAt?: string | null` and `accountStatus?: 'pendingVerification' | 'active' | 'suspended' | 'disabled'`.
The backend fills them in `AuthService.ToProfile` (see `../SpocOrbit.Platform/AUTH-002-BE-NOTES.md`). There is no new endpoint or table.

## Behaviour
- Every visit re-reads `/v1/auth/me`. Nothing is taken from query parameters. The page never calls verify-email.
- `/verify-email?token=…`: a `verified` or `alreadyVerified` result redirects (replace) to `/email-verified` after the account refresh. Signed out, it redirects to `/login` with `from: /email-verified`. Expired, invalid and failed results are unchanged.
- **States**
  - verified or already verified: success view
  - unverified: redirect to `/verify-email`
  - signed out: `/login`, then back here
  - `/me` error: Alert and Try again, with no account details shown
  - suspended or disabled: the real status (warning icon) and Contact Support instead of Go to Dashboard
- "Active" with a green check appears only for `accountStatus === 'active'`. A missing status (older API) shows "Not available" and the copy claims nothing.
- Verified On uses the approved format (`Nov 21, 2026, 09:42 PM`) in the browser time zone. A missing value shows "Not available" and never the current time.

## Links
| Button | Destination |
|---|---|
| Go to Dashboard | `/dashboard` |
| Set Up Profile | `/settings/profile` (still a placeholder, DG-AUTH-003) |
| View Features | `/features` |
| Create Project | `/websites` (entitlements are handled there; nothing is created automatically) |
| Getting Started Guide | `/help?topic=getting-started` |
| Contact Support | `/contact` |
| Start Free Trial | `useTrialPath()`, which is `/dashboard` when signed in |

## Open items
- [ ] Replace the cropped illustration with the source asset.
- [ ] BE: confirm whether suspended or disabled users can sign in at all. If not, State 7 is unreachable here.
- [ ] No profile-completion API exists, so no completion indicator is shown.
- [ ] The now-unused `verified` / `alreadyVerified` render branch in `VerifyEmailCard` can be removed in a cleanup pass.
- [ ] Visual check against the reference at 1440, 1024, 768 and 375 widths; PR screenshots.
