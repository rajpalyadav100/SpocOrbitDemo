# FE-LEGAL-004 — Public Refund Policy page (`/refund-policy`)

> Ticket id assumed (none supplied with the story).

## What changed
- New public route `/refund-policy` (`features/legal/RefundPolicyPage`) inside `PublicLayout`. It replaces the `/refund` placeholder, which now redirects with `Navigate replace`.
  - `REFUND_POLICY_PATH` / `LEGACY_REFUND_PATH` are in `publicNav.ts`. `/refund` was removed from `PUBLIC_PLACEHOLDERS`.
  - The footer's Legal › Refund Policy link now points here and shows the active purple pill.
  - The route title is "Refund Policy".
- Built to `19_SpocOrbit Refund Policy Page.png`, in this order:
  - hero (Legal pill, "Refund **Policy**", description, last updated, refund illustration);
  - On This Page (8 items) and the "Need Help?" card, beside 8 numbered cards;
  - the purple "Have a Refund-Related Question?" CTA.
- All copy, icons and destinations are in `features/legal/refundContent.ts`, verbatim from the approved story.
- Reused without changes: `PolicyHero`, `OnThisPageNav`, `useSectionNav` (scroll-spy, 96px offset, deep links), `LegalQueriesCard`, `ContactInfoRow`, `LegalHeroArt`, `resolveLegalDate`/`resolveEmail`, `CtaGrowthArt`.
- Additive, backward-compatible extensions (Privacy, Terms and Cookie output is unchanged):
  - `legalContent.ts`: optional `bulletLinks`. `PolicySection` renders those phrases of string bullets as router links.
  - `FeatureFinalCta.tsx`: optional `to`. When set, the CTA links there instead of the trial path.
- New components:
  - `NumberedSteps` (§3 `<ol>` with purple number circles and a bold mailto);
  - `RefundHeroIllustration` (shared legal art plus a ₹ refund badge and gold coins).
- New icons: `Gift` (§6), `ArrowLeftRight` (§7), `RefundRupee` (CTA). Styles: FE-LEGAL-004 block in `styles/privacy.scss`.
- `vite-env.d.ts`: `VITE_REFUND_SUPPORT_EMAIL`, `VITE_REFUND_LAST_UPDATED`.

## Destinations
| Element | Destination |
|---|---|
| Need Help? card, §3 step 1, §8 email | `mailto:support@spocdev.com` (`VITE_REFUND_SUPPORT_EMAIL`) |
| §8 phone | `tel:+919876543210` (`CONTACT_CONFIG`) |
| §8 address | `CONTACT_CONFIG.mapUrl` (new tab) |
| §7 "Upgrade or downgrade your plan" | `/pricing` when signed out, `/billing` when signed in |
| §7 "Cancel your subscription" | `/billing` (protected; login returns here) |
| Contact Support CTA | `/contact` |

No refund submission, billing, cancellation or support logic was added.

## Open items / sign-off
- **§7 links:** the reference shows these phrases as plain text. They use the in-text link style (body colour, underline on hover/focus). Product/design to confirm.
- **Support mailbox:** `support@spocdev.com` (design) differs from `CONTACT_CONFIG.email` (`support@spocorbit.com`). Kept as designed.
- **Phone** `+91 98765 43210` comes from `CONTACT_CONFIG` and needs business confirmation.
- **Hero and CTA art** are inline SVG recreations, not pixel-identical artwork. Swap them in if design supplies the assets.
- **Legal sign-off on the copy:** "Get credit (at our discretion)" is shown as written, with no guarantee.
- `.env.example` is not updated (no config changes). Add the two `VITE_REFUND_*` keys when config changes are allowed.
- **Pre-existing, not fixed:** `PublicHeader` overflows at about 1024px.
- **Not run as part of this change** (per instructions): typecheck, lint, tests, build, visual comparison, PR screenshots.
