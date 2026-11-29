import { Link } from 'react-router-dom';
import { ArrowRight, CirclePlay, Sparkles } from '../../components/icons';
import { useTrialPath } from '../home/useSignedIn';
import { ABOUT_HERO as H, MISSION_ANCHOR } from './aboutContent';
import { AboutImage } from './AboutImage';

/** FE-ABOUT-001 §2: category label, heading, description and CTAs, with the team photograph on the right. */
export function AboutHero() {
  const trialPath = useTrialPath();
  return (
    <section className="so-home-hero so-about-hero" aria-labelledby="so-about-hero-title">
      <div className="so-public-container so-home-hero__inner so-about-hero__inner">
        <div className="so-home-hero__copy">
          <p className="so-home-hero__eyebrow so-about-hero__label">
            <Sparkles size={13} /> {H.label}
          </p>
          <h1 id="so-about-hero-title" className="so-home-hero__title so-about-hero__title">
            {H.titleLines.map((line) => (
              <span key={line} className="so-about-hero__line">{line} </span>
            ))}
            <span className="so-about-hero__line">
              {H.titleLead}<span className="so-home-accent">{H.titleAccent}</span>
            </span>
          </h1>
          <p className="so-home-hero__description so-about-hero__description">{H.description}</p>
          <div className="so-home-hero__ctas">
            <Link to={trialPath} className="so-home-btn so-home-btn--primary so-home-btn--lg">
              {H.primaryCta} <ArrowRight size={18} />
            </Link>
            {H.storyUrl ? (
              <a href={H.storyUrl} target="_blank" rel="noopener noreferrer" className="so-home-btn so-home-btn--outline so-home-btn--lg">
                <CirclePlay size={20} /> {H.secondaryCta}
              </a>
            ) : (
              <a href={`#${MISSION_ANCHOR}`} className="so-home-btn so-home-btn--outline so-home-btn--lg">
                <CirclePlay size={20} /> {H.secondaryCta}
              </a>
            )}
          </div>
        </div>
        <div className="so-about-hero__visual">
          <div className="so-about-hero__frame">
            <AboutImage {...H.image} priority />
          </div>
        </div>
      </div>
    </section>
  );
}
