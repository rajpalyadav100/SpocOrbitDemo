import { Network } from '../../components/icons';
import { AboutImage } from '../about/AboutImage';
import { SITEMAP_HERO as H, SITEMAP_HERO_IMAGE } from './sitemapContent';

/** FE-SITEMAP-001 §4: Sitemap pill, heading and description on the left; the approved laptop, hierarchy and plant art on the right. */
export function SitemapHero() {
  return (
    <section className="so-sitemap-hero" aria-labelledby="so-sitemap-hero-title">
      <div className="so-public-container so-sitemap-hero__inner">
        <div className="so-sitemap-hero__copy">
          <p className="so-home-hero__eyebrow so-sitemap-hero__label">
            <Network size={16} /> {H.label}
          </p>
          <h1 id="so-sitemap-hero-title" className="so-home-hero__title so-sitemap-hero__title">{H.title}</h1>
          <p className="so-home-hero__description so-sitemap-hero__description">{H.description}</p>
        </div>
        <div className="so-sitemap-hero__visual" aria-hidden="true">
          <AboutImage {...SITEMAP_HERO_IMAGE} className="so-sitemap-hero__img" priority />
        </div>
      </div>
    </section>
  );
}
