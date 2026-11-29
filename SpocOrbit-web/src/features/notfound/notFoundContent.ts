import type { IconComponent } from '../../components/icons';
import { BookOpen, Headset, House, LayoutGrid } from '../../components/icons';
import { CONTACT_PATH, FEATURES_PATH, HELP_PATH, SITEMAP_PATH } from '../../components/publicNav';
import type { FinalCtaContent } from '../marketing/marketingTypes';

/** FE-404-001: copy and destinations for the branded 404 page. Every route comes from publicNav.ts (no new routes). */

export const NOT_FOUND_HERO = {
  title: 'Page Not Found',
  description: 'Oops! The page you’re looking for doesn’t exist or has been moved.',
  /** Cropped from the approved reference (FE-404-001-NOTES.md); replace with the designer's source at the same path. */
  illustration: { src: '/marketing/notfound/not-found-hero.webp', width: 784, height: 392 },
};

export interface NotFoundCard {
  title: string;
  description: string;
  to: string;
  icon: IconComponent;
}

/** Fixed order of the reference. */
export const NOT_FOUND_CARDS: NotFoundCard[] = [
  { title: 'Home', description: 'Go to the homepage of SpocOrbit.', to: '/', icon: House },
  { title: 'Features', description: 'Explore our powerful features.', to: FEATURES_PATH, icon: LayoutGrid },
  { title: 'Help Center', description: 'Find guides, tutorials and FAQs.', to: HELP_PATH, icon: BookOpen },
  { title: 'Contact Us', description: 'Still need help? Get in touch with us.', to: CONTACT_PATH, icon: Headset },
];

/** The Sitemap page scrolls to and focuses its search field when opened with this hash (FE-404-001 §6). */
export const SITEMAP_SEARCH_ANCHOR = 'so-sitemap-search-input';

export const NOT_FOUND_ACTIONS = {
  home: 'Go to Home',
  search: 'Search the Site',
  searchTo: `${SITEMAP_PATH}#${SITEMAP_SEARCH_ANCHOR}`,
};

export const NOT_FOUND_CTA: FinalCtaContent = {
  title: 'Explore SpocOrbit',
  description: 'All-in-one SEO, marketing and AI growth platform for your business.',
  cta: 'Start Free Trial',
};
