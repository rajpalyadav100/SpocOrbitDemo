import { useEffect, useMemo } from 'react';
import { useLocation, useSearchParams } from 'react-router-dom';
import { ChartBarsUp } from '../../components/icons';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { SITEMAP_CTA, SITEMAP_ENTRIES } from './sitemapContent';
import { groupByCategory, searchSitemap, toSitemapQuery } from './sitemapLib';
import { SitemapHero } from './SitemapHero';
import { SitemapSearch } from './SitemapSearch';
import { SitemapGrid } from './SitemapGrid';
import { QuickLinks } from './QuickLinks';
import { CantFindBanner } from './CantFindBanner';

/**
 * FE-SITEMAP-001: public Sitemap page (/sitemap), inside PublicLayout (shared header and footer), in the approved
 * reference's section order. The search term lives in the URL (?q=) so the back button restores it; cards and results
 * are generated from the same frontend config (sitemapContent.ts). No backend search.
 */
export function SitemapPage() {
  const [params, setParams] = useSearchParams();
  const query = toSitemapQuery(params);
  const groups = useMemo(() => groupByCategory(searchSitemap(SITEMAP_ENTRIES, query)), [query]);

  // FE-404-001: "Search the Site" opens /sitemap#so-sitemap-search-input; the router changes the hash but does not scroll
  // or focus (same pattern as IntegrationsPage).
  const { hash } = useLocation();
  useEffect(() => {
    if (!hash) return;
    const target = document.getElementById(hash.slice(1));
    target?.scrollIntoView?.({ behavior: 'smooth', block: 'center' });
    target?.focus({ preventScroll: true });
  }, [hash]);

  /** An empty search clears it. */
  const search = (q: string) => setParams(q ? { q } : {});
  const clear = () => setParams({});

  return (
    <div className="so-home so-mkt so-sitemap">
      <SitemapHero />
      <SitemapSearch query={query} onSearch={search} />
      <SitemapGrid query={query} groups={groups} onClear={clear} />
      <QuickLinks />
      <CantFindBanner />
      <FeatureFinalCta content={SITEMAP_CTA} icon={<ChartBarsUp size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}
