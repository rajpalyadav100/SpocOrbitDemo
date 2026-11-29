import { Headset, Mail } from '../../components/icons';
import type { LegalQueriesContent } from './legalContent';

/**
 * FE-LEGAL-001 §5 / FE-LEGAL-002 §5: headset card under the On This Page nav; the email opens the visitor's mail client
 * (no form, no API). Without a configured mailbox the button is omitted rather than linking nowhere.
 */
export function LegalQueriesCard({ content, email, emailHref }: { content: LegalQueriesContent; email: string; emailHref: string }) {
  return (
    <section className="so-policy-queries" aria-labelledby="so-policy-queries-title">
      <h2 id="so-policy-queries-title" className="so-policy-queries__title">
        <Headset size={30} className="so-policy-queries__icon" />
        {content.title}
      </h2>
      <p className="so-policy-queries__text">{content.description}</p>
      {emailHref ? (
        <a href={emailHref} className="so-policy-queries__email">
          <Mail size={20} /> {email}
        </a>
      ) : null}
    </section>
  );
}
