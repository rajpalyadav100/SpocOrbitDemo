import { Link } from 'react-router-dom';
import { ArrowRight } from '../../components/icons';
import { FINAL_CTA } from './homeContent';
import { useTrialPath } from './useSignedIn';

/** FE-HOME-001 §9: purple gradient call-to-action banner with the growth illustration. */
export function FinalCta() {
  const trialPath = useTrialPath();
  return (
    <section className="so-home-section so-home-section--tight" aria-labelledby="so-home-cta-title">
      <div className="so-public-container">
        <div className="so-home-cta">
          <div className="so-home-cta__copy">
            <h2 id="so-home-cta-title" className="so-home-cta__title">{FINAL_CTA.title}</h2>
            <p className="so-home-cta__description">{FINAL_CTA.description}</p>
          </div>
          <Link to={trialPath} className="so-home-btn so-home-btn--light so-home-btn--lg">
            {FINAL_CTA.cta} <ArrowRight size={18} />
          </Link>
          <img className="so-home-cta__illustration" src={FINAL_CTA.illustration} alt="" width={150} height={110} loading="lazy" aria-hidden="true" />
        </div>
      </div>
    </section>
  );
}
