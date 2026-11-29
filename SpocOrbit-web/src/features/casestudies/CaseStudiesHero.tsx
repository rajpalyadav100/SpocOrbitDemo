import { Link } from 'react-router-dom';
import { ArrowRight, CirclePlay } from '../../components/icons';
import { useTrialPath } from '../home/useSignedIn';
import { CASE_HERO as H, MORE_STORIES_ANCHOR } from './caseStudyContent';
import { CaseStudiesHeroIllustration } from './CaseStudiesHeroIllustration';

/** FE-CASE-001 §2: category label, heading, description and CTAs, with the growth dashboard illustration on the right. */
export function CaseStudiesHero() {
  const trialPath = useTrialPath();
  const LabelIcon = H.labelIcon;
  return (
    <section className="so-home-hero so-case-hero" aria-labelledby="so-case-hero-title">
      <div className="so-public-container so-home-hero__inner so-case-hero__inner">
        <div className="so-home-hero__copy">
          <p className="so-home-hero__eyebrow so-case-hero__label">
            <LabelIcon size={15} /> {H.label}
          </p>
          <h1 id="so-case-hero-title" className="so-home-hero__title so-case-hero__title">
            <span className="so-case-hero__line">{H.titleLead} </span>
            <span className="so-case-hero__line so-home-accent">{H.titleAccent}</span>
          </h1>
          <p className="so-home-hero__description so-case-hero__description">{H.description}</p>
          <div className="so-home-hero__ctas">
            <Link to={trialPath} className="so-home-btn so-home-btn--primary so-home-btn--lg">
              {H.primaryCta} <ArrowRight size={18} />
            </Link>
            {H.storyUrl ? (
              <a href={H.storyUrl} target="_blank" rel="noopener noreferrer" className="so-home-btn so-home-btn--outline so-home-btn--lg">
                <CirclePlay size={20} /> {H.secondaryCta}
              </a>
            ) : (
              <a href={`#${MORE_STORIES_ANCHOR}`} className="so-home-btn so-home-btn--outline so-home-btn--lg">
                <CirclePlay size={20} /> {H.secondaryCta}
              </a>
            )}
          </div>
        </div>
        <div className="so-case-hero__visual">
          <CaseStudiesHeroIllustration />
        </div>
      </div>
    </section>
  );
}
