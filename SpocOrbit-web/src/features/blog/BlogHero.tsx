import { BookOpen } from '../../components/icons';
import { AboutImage } from '../about/AboutImage';
import { BLOG_HERO as H, BLOG_HERO_IMAGE } from './blogContent';

/**
 * FE-BLOG-001 §2: Resources label, heading and description, with the approved blog illustration (laptop, books, plant,
 * SpocOrbit mug) bleeding to the right edge of the hero. No CTAs.
 */
export function BlogHero() {
  return (
    <section className="so-blog-hero" aria-labelledby="so-blog-hero-title">
      <div className="so-public-container so-blog-hero__inner">
        <div className="so-blog-hero__copy">
          <p className="so-home-hero__eyebrow so-blog-hero__label">
            <BookOpen size={15} /> {H.label}
          </p>
          <h1 id="so-blog-hero-title" className="so-home-hero__title so-blog-hero__title">
            <span className="so-blog-hero__line">{H.titleLead} </span>
            <span className="so-blog-hero__line">
              {H.titleTail}<span className="so-home-accent">{H.titleAccent}</span>
            </span>
          </h1>
          <p className="so-home-hero__description so-blog-hero__description">{H.description}</p>
        </div>
      </div>
      <div className="so-blog-hero__visual" aria-hidden="true">
        <AboutImage {...BLOG_HERO_IMAGE} className="so-blog-hero__img" priority />
      </div>
    </section>
  );
}
