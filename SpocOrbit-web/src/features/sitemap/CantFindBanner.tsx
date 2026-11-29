import { Link } from 'react-router-dom';
import { ArrowRight } from '../../components/icons';
import { CONTACT_PATH, HELP_PATH } from '../../components/publicNav';
import { AboutImage } from '../about/AboutImage';
import { CANT_FIND as C, CANT_FIND_IMAGE } from './sitemapContent';

/** FE-SITEMAP-001 §8: two-column "Can't Find a Page?" banner (illustration left; copy, Help Center and Contact right). */
export function CantFindBanner() {
  return (
    <section className="so-sitemap-section" aria-labelledby="so-sitemap-cantfind-title">
      <div className="so-public-container">
        <div className="so-sitemap-cantfind">
          <div className="so-sitemap-cantfind__visual" aria-hidden="true">
            <AboutImage {...CANT_FIND_IMAGE} className="so-sitemap-cantfind__img" />
          </div>
          <div className="so-sitemap-cantfind__copy">
            <h2 id="so-sitemap-cantfind-title" className="so-sitemap-cantfind__title">{C.title}</h2>
            <p className="so-sitemap-cantfind__description">{C.description}</p>
            <div className="so-sitemap-cantfind__actions">
              <Link to={HELP_PATH} className="so-home-btn so-home-btn--primary">{C.primary} <ArrowRight size={18} /></Link>
              <Link to={CONTACT_PATH} className="so-home-btn so-home-btn--outline">{C.secondary}</Link>
            </div>
          </div>
        </div>
      </div>
    </section>
  );
}
