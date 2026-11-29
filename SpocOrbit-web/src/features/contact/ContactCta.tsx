import { ArrowRight, Headset } from '../../components/icons';
import { CONTACT_CTA as C } from './contactContent';

/**
 * FE-CONTACT-001 §8: Still Have Questions? banner. Same visual as the marketing final CTA (.so-home-cta.so-mkt-cta),
 * but Talk to an Expert opens the sales contact flow on this page (the message form) instead of registration.
 */
export function ContactCta({ onTalkToExpert }: { onTalkToExpert: () => void }) {
  return (
    <section className="so-home-section so-home-section--tight so-contact-cta" aria-labelledby="so-contact-cta-title">
      <div className="so-public-container">
        <div className="so-home-cta so-mkt-cta">
          <span className="so-mkt-cta__icon" aria-hidden="true"><Headset size={52} strokeWidth={1.6} /></span>
          <div className="so-home-cta__copy">
            <h2 id="so-contact-cta-title" className="so-home-cta__title">{C.title}</h2>
            <p className="so-home-cta__description">{C.description}</p>
          </div>
          <button type="button" className="so-home-btn so-home-btn--light so-home-btn--lg" onClick={onTalkToExpert}>
            {C.cta} <ArrowRight size={18} />
          </button>
        </div>
      </div>
    </section>
  );
}
