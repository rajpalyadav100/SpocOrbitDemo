import { Cookie, Settings } from '../../components/icons';
import { openCookiePreferences } from '../../consent/cookieConsent';
import type { LegalQueriesContent } from './legalContent';

/**
 * FE-LEGAL-003 §5: "Your Choices" card under the On This Page nav (same card as LegalQueriesCard). Manage Cookies opens
 * the single cookie preference center (consent/CookiePreferenceCenter).
 */
export function YourChoicesCard({ content }: { content: LegalQueriesContent & { cta: string } }) {
  return (
    <section className="so-policy-queries so-cookie-choices" aria-labelledby="so-cookie-choices-title">
      <h2 id="so-cookie-choices-title" className="so-policy-queries__title">
        <Cookie size={36} className="so-policy-queries__icon" />
        {content.title}
      </h2>
      <p className="so-policy-queries__text">{content.description}</p>
      <button type="button" className="so-policy-queries__email so-cookie-choices__btn" onClick={openCookiePreferences} aria-haspopup="dialog">
        <Settings size={20} /> {content.cta}
      </button>
    </section>
  );
}
