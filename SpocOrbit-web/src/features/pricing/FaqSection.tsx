import { Link } from 'react-router-dom';
import { ArrowRight } from '../../components/icons';
import { FAQ } from './pricingContent';
import { FaqAccordion } from './FaqAccordion';

/** The existing public FAQ destination (PUBLIC_PLACEHOLDERS in components/publicNav.ts). */
export const FAQ_PATH = '/faqs';

/** Decorative speech bubble with a question mark (left column of the FAQ section). */
function FaqIllustration() {
  return (
    <svg className="so-pricing-faq__art" viewBox="0 0 96 86" width="96" height="86" aria-hidden="true">
      <circle cx="54" cy="40" r="34" className="so-pricing-faq__art-bubble" />
      <path d="M28 64 L16 80 L40 70 Z" className="so-pricing-faq__art-bubble" />
      <circle cx="30" cy="48" r="16" className="so-pricing-faq__art-back" />
      <circle cx="26" cy="49" r="2.4" className="so-pricing-faq__art-dot" />
      <circle cx="33" cy="49" r="2.4" className="so-pricing-faq__art-dot" />
      <text x="56" y="56" textAnchor="middle" className="so-pricing-faq__art-mark">?</text>
    </svg>
  );
}

/** FE-PRICE-001 §6: two-column FAQ (illustration, heading, description, View All FAQs | accordion). */
export function FaqSection() {
  return (
    <section className="so-home-section so-pricing-faq" aria-labelledby="so-pricing-faq-title">
      <div className="so-public-container so-pricing-faq__inner">
        <div className="so-pricing-faq__intro">
          <FaqIllustration />
          <div>
            <h2 id="so-pricing-faq-title" className="so-pricing-faq__title">
              {FAQ.titleLines[0]} <br />
              {FAQ.titleLines[1]}<span className="so-home-accent">{FAQ.titleAccent}</span>
            </h2>
            <p className="so-pricing-faq__description">
              {FAQ.description[0]} <br />
              {FAQ.description[1]}
            </p>
            <Link to={FAQ_PATH} className="so-home-btn so-home-btn--outline so-pricing-faq__all">
              {FAQ.viewAll} <ArrowRight size={16} />
            </Link>
          </div>
        </div>
        <FaqAccordion items={FAQ.items} />
      </div>
    </section>
  );
}
