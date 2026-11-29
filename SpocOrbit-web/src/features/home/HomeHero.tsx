import { Link } from 'react-router-dom';
import { ArrowRight, CircleCheck, CirclePlay, Sparkles } from '../../components/icons';
import { HERO } from './homeContent';
import { DashboardPreview } from './DashboardPreview';
import { useTrialPath } from './useSignedIn';

/** FE-HOME-001 §2: hero (copy, highlights, CTAs, trust line) with the dashboard preview on the right. */
export function HomeHero() {
  const trialPath = useTrialPath();
  const demoUrl: string = HERO.demoUrl;
  return (
    <section className="so-home-hero" aria-labelledby="so-home-hero-title">
      <div className="so-public-container so-home-hero__inner">
        <div className="so-home-hero__copy">
          <p className="so-home-hero__eyebrow">
            <Sparkles size={13} /> {HERO.eyebrow}
          </p>
          <h1 id="so-home-hero-title" className="so-home-hero__title">
            {HERO.titleLine1}
            <br />
            {HERO.titleLine2} <span className="so-home-accent">{HERO.titleAccent}</span>
          </h1>
          <p className="so-home-hero__description">{HERO.description}</p>
          <ul className="so-home-hero__highlights">
            {HERO.highlights.map((h) => (
              <li key={h}>
                <CircleCheck size={18} className="so-home-tick" /> {h}
              </li>
            ))}
          </ul>
          <div className="so-home-hero__ctas">
            <Link to={trialPath} className="so-home-btn so-home-btn--primary so-home-btn--lg">
              {HERO.primaryCta} <ArrowRight size={18} />
            </Link>
            {demoUrl ? (
              <a href={demoUrl} target="_blank" rel="noopener noreferrer" className="so-home-btn so-home-btn--outline so-home-btn--lg">
                <CirclePlay size={20} /> {HERO.secondaryCta}
              </a>
            ) : (
              <Link to="/#features" className="so-home-btn so-home-btn--outline so-home-btn--lg">
                <CirclePlay size={20} /> {HERO.secondaryCta}
              </Link>
            )}
          </div>
          <ul className="so-home-hero__trust">
            {HERO.trust.map((t) => (
              <li key={t}>
                <CircleCheck size={15} className="so-home-tick" /> {t}
              </li>
            ))}
          </ul>
        </div>
        <div className="so-home-hero__visual">
          <DashboardPreview />
        </div>
      </div>
    </section>
  );
}
