import { NavLink } from 'react-router-dom';
import { ChevronRight } from '../../components/icons';
import { DemoLink } from '../help/DemoLink';
import { DEMO_UNAVAILABLE, SITEMAP_SEARCH, type SitemapEntry } from './sitemapContent';
import type { SitemapGroup } from './sitemapLib';

function EntryItem({ entry }: { entry: SitemapEntry }) {
  const chevron = <ChevronRight size={16} strokeWidth={2.4} className="so-sitemap-card__chevron" />;
  if (entry.demo) {
    return (
      <DemoLink className="so-sitemap-card__link" noteClassName="so-sitemap-card__note" note={DEMO_UNAVAILABLE}>
        {chevron}{entry.title}
      </DemoLink>
    );
  }
  if (!entry.route) {
    return (
      <span className="so-sitemap-card__link is-unavailable">
        {chevron}{entry.title} <span className="so-sitemap-card__soon">{SITEMAP_SEARCH.unavailable}</span>
      </span>
    );
  }
  return (
    // `end`: the current page (Sitemap) gets aria-current="page"; "/" is not active on every page.
    <NavLink to={entry.route} end className="so-sitemap-card__link">
      {chevron}{entry.title}
    </NavLink>
  );
}

/** FE-SITEMAP-001 §6: one category card (icon tile, title, page links in config order). */
export function SitemapCategoryCard({ group }: { group: SitemapGroup }) {
  const { category, entries } = group;
  const Icon = category.icon;
  const titleId = `so-sitemap-cat-${category.key}`;
  return (
    <li className="so-sitemap-card">
      <div className="so-sitemap-card__head">
        <span className="so-sitemap-card__icon" aria-hidden="true"><Icon size={30} strokeWidth={1.8} /></span>
        <h3 id={titleId} className="so-sitemap-card__title">{category.title}</h3>
      </div>
      <ul className="so-sitemap-card__links" aria-labelledby={titleId}>
        {entries.map((e) => (
          <li key={e.title}><EntryItem entry={e} /></li>
        ))}
      </ul>
    </li>
  );
}
