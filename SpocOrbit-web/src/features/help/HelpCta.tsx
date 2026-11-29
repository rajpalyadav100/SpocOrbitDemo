import { ArrowRight, Calendar, Rocket } from '../../components/icons';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { HELP_CTA as C, NEED_HELP } from './helpContent';
import { DemoLink } from './DemoLink';

/**
 * FE-HELP-001 §8: Still Have Questions? banner. Same visual as the marketing final CTA (.so-home-cta.so-mkt-cta), but
 * Book a Demo uses the approved booking destination instead of registration (as ContactCta varies its action).
 */
export function HelpCta() {
  return (
    <section className="so-home-section so-home-section--tight so-help-cta" aria-labelledby="so-help-cta-title">
      <div className="so-public-container">
        <div className="so-home-cta so-mkt-cta so-mkt-cta--art">
          <span className="so-mkt-cta__icon" aria-hidden="true"><Rocket size={52} strokeWidth={1.6} /></span>
          <div className="so-home-cta__copy">
            <h2 id="so-help-cta-title" className="so-home-cta__title">{C.title}</h2>
            <p className="so-home-cta__description">{C.description}</p>
          </div>
          <div className="so-help-cta__action">
            <DemoLink className="so-home-btn so-home-btn--light so-home-btn--lg" noteClassName="so-help-cta__note" note={NEED_HELP.demoUnavailable}>
              <Calendar size={18} /> {C.cta} <ArrowRight size={18} />
            </DemoLink>
          </div>
          <CtaGrowthArt />
        </div>
      </div>
    </section>
  );
}
