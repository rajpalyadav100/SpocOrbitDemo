/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_API_BASE_URL?: string;
  /** DG-ON-012: set to 'true' once the backend serves /performance/reports. */
  readonly VITE_PERF_REPORTS_ENABLED?: string;
  /** DG-ON-012: set to 'true' once the backend serves /performance/schedule. */
  readonly VITE_PERF_SCHEDULE_ENABLED?: string;
  /** DG-ON-012: set to 'true' once the backend serves /performance/settings. */
  readonly VITE_PERF_SETTINGS_ENABLED?: string;
  /** UTH-001: reset-link lifetime shown on the "Check your email" screen (defaults to 30). */
  readonly VITE_RESET_LINK_EXPIRY_MINUTES?: string;
  /** AUTH-002: verification-link lifetime shown on "Verify your email" (defaults to 24). */
  readonly VITE_VERIFY_LINK_EXPIRY_HOURS?: string;
  /** AUTH-002: resend cooldown used when the server sends none (defaults to 60). */
  readonly VITE_RESEND_COOLDOWN_SECONDS?: string;
  /** AUTH-002: Terms of Service / Privacy Policy links on Register (default to /terms and /privacy). */
  readonly VITE_TERMS_URL?: string;
  readonly VITE_PRIVACY_URL?: string;
  /** FE-CONTACT-001: approved business contact details on /contact (defaults in features/contact/contactConfig.ts). */
  readonly VITE_CONTACT_EMAIL?: string;
  readonly VITE_CONTACT_PHONE?: string;
  readonly VITE_CONTACT_WHATSAPP?: string;
  /** FE-CONTACT-001: approved demo-scheduling URL. Empty = Schedule a Demo is shown disabled. */
  readonly VITE_CONTACT_BOOKING_URL?: string;
  /** FE-SEC-001: approved, verified uptime commitment shown on /security (e.g. '99.9%'). Empty = the High availability fallback. */
  readonly VITE_PUBLIC_UPTIME_SLA?: string;
  /** FE-SEC-001: approved Security Overview video URL (hero "Watch Security Overview"). Empty = the button opens /contact. */
  readonly VITE_SECURITY_OVERVIEW_URL?: string;
  /** FE-LEGAL-001: privacy team mailbox on /privacy-policy (defaults to privacy@spocdev.com). */
  readonly VITE_PRIVACY_EMAIL?: string;
  /** FE-LEGAL-001: approved policy version date, ISO yyyy-mm-dd (defaults to the approved 2026-11-19). */
  readonly VITE_PRIVACY_LAST_UPDATED?: string;
  /** FE-LEGAL-002: "Questions About These Terms?" mailbox on /terms (defaults to support@spocdev.com). */
  readonly VITE_TERMS_SUPPORT_EMAIL?: string;
  /** FE-LEGAL-002: Terms section 13 legal mailbox (defaults to legal@spocdev.com). */
  readonly VITE_LEGAL_EMAIL?: string;
  /** FE-LEGAL-002: approved terms version date, ISO yyyy-mm-dd (defaults to the approved 2026-11-19). */
  readonly VITE_TERMS_LAST_UPDATED?: string;
  /** FE-LEGAL-003: approved cookie policy version date, ISO yyyy-mm-dd (defaults to the approved 2026-11-19). */
  readonly VITE_COOKIE_LAST_UPDATED?: string;
  /** FE-LEGAL-004: support mailbox on /refund-policy (defaults to support@spocdev.com). */
  readonly VITE_REFUND_SUPPORT_EMAIL?: string;
  /** FE-LEGAL-004: approved refund policy version date, ISO yyyy-mm-dd (defaults to the approved 2026-11-19). */
  readonly VITE_REFUND_LAST_UPDATED?: string;
  /** FE-LOGIN-001: comma-separated social sign-in providers configured on the API (google,microsoft,github). Unset = all three. */
  readonly VITE_AUTH_PROVIDERS?: string;
}
interface ImportMeta {
  readonly env: ImportMetaEnv;
}
