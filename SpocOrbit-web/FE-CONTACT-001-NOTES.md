# FE-CONTACT-001 — Public Contact Us page (`/contact`)

Replaces the `/contact` placeholder with the approved design (7_SpocOrbit Contact Us Page.png), inside `PublicLayout` (shared header and footer).

## Decisions
- **Contact form API:** the frontend posts to `POST /api/v1/contact` (`api/contactApi.ts`, `types/contact.ts`). **This endpoint does not exist yet in SpocOrbit.Platform. It is a backend dependency.** Until it ships, submitting shows the real API error. There is no simulated success.
  - Proposed contract: anonymous; body `{ fullName, email, phone?, company?, subject, message }`; response `ApiResponse<{ id }>`.
  - The backend also needs a rate-limit policy, spam protection, and delivery to support. `Email:SupportEmail` is empty in appsettings.
- **Business details:** `features/contact/contactConfig.ts` is the single source of truth.
  - The `VITE_CONTACT_EMAIL`, `VITE_CONTACT_PHONE`, `VITE_CONTACT_WHATSAPP` and `VITE_CONTACT_BOOKING_URL` env keys override the defaults, which are the design values.
  - A key set to an empty string hides its card.
  - `.env.example` was not changed (no configuration changes in this story).
- **Book a Demo:** no approved scheduling URL exists, so the button renders disabled with a note pointing to the form.
- **Map:** approved static image + HTML marker and label. There is no map API key. Every map link uses Google Maps search/directions URLs built from the configured address.
- **Visit Office** opens directions. **Talk to an Expert** scrolls to the form, preselects "Sales & Pricing" and focuses Full Name.

## Pending approval / assets (before release)
- Phone and WhatsApp `+91 98765 43210` and `support@spocorbit.com` come from the design. The phone number looks like a placeholder.
- Company name casing: the design says "SPOCDEV Technologies"; `brand.companyName` says "SpocDev Technologies".
- FAQ answers and subject categories (`contactContent.ts`).
- Images are **TEMPORARY cuts from the approved reference design** (same approach as FE-ABOUT-001). Replace them with the original exports, ideally at 2x:
  - `public/marketing/contact/hero-support.webp` (635×282). Includes the lavender backdrop, the chat bubble and the typing indicator. The hero is flush with the right edge at 56vw, capped at 820px; its left-edge colour `#f8f4fe` is the hero background.
  - `public/marketing/contact/office-building.webp` (426×181)
  - `public/marketing/contact/office-map.webp` (478×205). The marker and label are part of the image (`OFFICE.map.markerInImage = true`). With a plain map export, set it to `false` and the HTML marker is drawn.

## Reuse
- `PublicLayout`, `PublicHeader` and `PublicFooter`.
- `FaqAccordion` (pricing).
- `AboutImage` (image fallback).
- `.so-home-cta.so-mkt-cta` banner styles.
- `copyText` (`features/fixes/lib/code.ts`) and `showToast`/`ToastRegion`.
- `Field`, `Alert`, plus `isEmail`, `isValid` and `focusFirstError`. `isPhone` was added to `features/auth/validation.ts`.
- New icons: Phone, WhatsApp, MapPin and Headset.

## Out of scope (noted)
- Footer social links are empty by existing convention (`SOCIAL_LINKS`).
- Backend `PlanController.List` is `[AllowAnonymous]` but not on `ControllerAuthorizationTests`' allowlist.
