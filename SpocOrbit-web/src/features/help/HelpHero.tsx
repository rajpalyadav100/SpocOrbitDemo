import { CircleHelp } from '../../components/icons';
import { AboutImage } from '../about/AboutImage';
import { HELP_HERO as H, HELP_HERO_IMAGE } from './helpContent';
import { HelpSearch } from './HelpSearch';
import { PopularTopics } from './PopularTopics';

/**
 * FE-HELP-001 §2: Help Center label, heading, description, search and Popular Topics on the left; the approved
 * illustration (laptop, question mark, headset, plant, books) on the right.
 */
export function HelpHero({ query, onSearch }: { query: string; onSearch: (q: string) => void }) {
  return (
    <section className="so-help-hero" aria-labelledby="so-help-hero-title">
      <div className="so-public-container so-help-hero__inner">
        <div className="so-help-hero__copy">
          <p className="so-home-hero__eyebrow so-help-hero__label">
            <CircleHelp size={15} /> {H.label}
          </p>
          <h1 id="so-help-hero-title" className="so-home-hero__title so-help-hero__title">
            {H.titleLead}<span className="so-home-accent">{H.titleAccent}</span>
          </h1>
          <p className="so-home-hero__description so-help-hero__description">{H.description}</p>
          <HelpSearch query={query} onSearch={onSearch} />
          <PopularTopics />
        </div>
        <div className="so-help-hero__visual" aria-hidden="true">
          <AboutImage {...HELP_HERO_IMAGE} className="so-help-hero__img" priority />
        </div>
      </div>
    </section>
  );
}
