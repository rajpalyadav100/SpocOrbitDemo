import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { ArrowRight, CircleCheck, CirclePlay } from '../../components/icons';
import { Breadcrumbs, type Crumb } from '../../components/Breadcrumbs';
import { useTrialPath } from '../home/useSignedIn';
import type { FeatureHeroContent } from './marketingTypes';

/**
 * FE-MKT-001 §2 / FE-MKT-002: breadcrumb, category label, heading, CTAs and trust line, with the page's
 * dashboard preview on the right. Shared by every public feature page.
 * FE-MKT-004: breadcrumb and trust line are optional; the secondary button's icon and fallback are configurable.
 */
export function FeatureHero({ breadcrumb, content: h, preview }: { breadcrumb?: Crumb[]; content: FeatureHeroContent; preview: ReactNode }) {
  const trialPath = useTrialPath();
  const LabelIcon = h.labelIcon;
  const SecondaryIcon = h.secondaryIcon ?? CirclePlay;
  const hasAccentLine = Boolean(h.titleAccentLead || h.titleAccentTail);
  return (
    <section className="so-home-hero so-mkt-hero" aria-labelledby="so-mkt-hero-title">
      <div className="so-public-container so-home-hero__inner so-mkt-hero__inner">
        <div className="so-home-hero__copy">
          {breadcrumb && (
            <div className="so-mkt-crumbs">
              <Breadcrumbs items={breadcrumb} />
            </div>
          )}
          <p className="so-mkt-hero__label">
            <span className="so-mkt-hero__label-icon" aria-hidden="true"><LabelIcon size={16} /></span>
            {h.label}
          </p>
          <h1 id="so-mkt-hero-title" className="so-home-hero__title so-mkt-hero__title">
            {h.titleLines.map((line) => (
              <span key={line} className="so-mkt-hero__line">{line} </span>
            ))}
            {hasAccentLine ? (
              <span className="so-mkt-hero__line">
                {h.titleAccentLead}<span className="so-home-accent">{h.titleAccent}</span>{h.titleAccentTail}
              </span>
            ) : (
              <span className="so-mkt-hero__line so-home-accent">{h.titleAccent}</span>
            )}
          </h1>
          <p className="so-home-hero__description so-mkt-hero__description">{h.description}</p>
          <div className="so-home-hero__ctas">
            <Link to={trialPath} className="so-home-btn so-home-btn--primary so-home-btn--lg">
              {h.primaryCta} <ArrowRight size={18} />
            </Link>
            {h.demoUrl ? (
              <a href={h.demoUrl} target="_blank" rel="noopener noreferrer" className="so-home-btn so-home-btn--outline so-home-btn--lg">
                <SecondaryIcon size={20} /> {h.secondaryCta}
              </a>
            ) : (
              <Link to={h.secondaryFallback ?? '/#features'} className="so-home-btn so-home-btn--outline so-home-btn--lg">
                <SecondaryIcon size={20} /> {h.secondaryCta}
              </Link>
            )}
          </div>
          {h.trust && h.trust.length > 0 && (
            <ul className="so-home-hero__trust">
              {h.trust.map((t) => (
                <li key={t}>
                  <CircleCheck size={15} className="so-mkt-tick" /> {t}
                </li>
              ))}
            </ul>
          )}
        </div>
        <div className="so-home-hero__visual">{preview}</div>
      </div>
    </section>
  );
}
