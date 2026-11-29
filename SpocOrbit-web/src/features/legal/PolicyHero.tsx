import type { ReactNode } from 'react';
import { Calendar } from '../../components/icons';
import type { LegalHeroContent } from './legalContent';

/**
 * FE-LEGAL-001 §2 / FE-LEGAL-002 §2: Legal label, two-tone heading, description and last-updated date, with the page's
 * illustration on the right. Reuses the marketing hero layout classes; unlike FeatureHero it has no CTAs.
 */
export function PolicyHero({ hero: h, lastUpdatedIso, lastUpdatedLabel, illustration }: {
  hero: LegalHeroContent;
  lastUpdatedIso: string;
  lastUpdatedLabel: string;
  illustration: ReactNode;
}) {
  const LabelIcon = h.labelIcon;
  return (
    <section className="so-home-hero so-mkt-hero so-policy-hero" aria-labelledby="so-policy-hero-title">
      <div className="so-public-container so-home-hero__inner so-mkt-hero__inner">
        <div className="so-home-hero__copy">
          <p className="so-mkt-hero__label">
            <span className="so-mkt-hero__label-icon" aria-hidden="true"><LabelIcon size={16} /></span>
            {h.label}
          </p>
          <h1 id="so-policy-hero-title" className="so-home-hero__title so-mkt-hero__title">
            {h.titleLead} <span className="so-home-accent">{h.titleAccent}</span>
          </h1>
          <p className="so-home-hero__description so-mkt-hero__description">{h.description}</p>
          <p className="so-policy-hero__updated">
            <Calendar size={20} className="so-policy-hero__updated-icon" />
            Last updated: <time dateTime={lastUpdatedIso}>{lastUpdatedLabel}</time>
          </p>
        </div>
        <div className="so-home-hero__visual so-policy-hero__visual">{illustration}</div>
      </div>
    </section>
  );
}
