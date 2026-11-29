import { useEffect, useMemo, useRef } from 'react';
import { useSearchParams } from 'react-router-dom';
import { StatsStrip } from '../home/StatsStrip';
import { HELP_ARTICLES, HELP_STATS } from './helpContent';
import { categoryCounts, featuredArticles, filterLabel, isFiltered, searchArticles, toHelpFilter } from './helpLib';
import { HelpHero } from './HelpHero';
import { HelpResults } from './HelpResults';
import { QuickAccessCards } from './QuickAccessCards';
import { CategoryGrid } from './CategoryGrid';
import { FeaturedGuides } from './FeaturedGuides';
import { NeedMoreHelp } from './NeedMoreHelp';
import { HelpCta } from './HelpCta';

const counts = categoryCounts(HELP_ARTICLES);
const featured = featuredArticles(HELP_ARTICLES);

/**
 * FE-HELP-001: public Help Center (/help), inside PublicLayout (shared header and footer), in the approved reference's
 * section order. Search, topic, category and content-type filters live in the URL (?q=&category=&topic=&type=) so the
 * back button restores them; while one is active a results panel appears under the hero. Content is static (no help
 * API yet); see helpLib.ts.
 */
export function HelpCenterPage() {
  const [params, setParams] = useSearchParams();
  const paramKey = params.toString();
  const filter = useMemo(() => toHelpFilter(new URLSearchParams(paramKey)), [paramKey]);
  const results = useMemo(() => searchArticles(HELP_ARTICLES, filter), [filter]);
  const filtered = isFiltered(filter);
  const resultsRef = useRef<HTMLElement>(null);

  // Bring the results into view whenever the filters change (search, chip, card or back button).
  useEffect(() => {
    if (filtered) resultsRef.current?.scrollIntoView?.({ behavior: 'smooth', block: 'start' });
  }, [filtered, paramKey]);

  /** A hero search runs across all help content; an empty search clears it. */
  const search = (q: string) => setParams(q ? { q } : {});
  const clear = () => setParams({});

  return (
    <div className="so-home so-mkt so-help">
      <HelpHero query={filter.q} onSearch={search} />
      {filtered && <HelpResults ref={resultsRef} label={filterLabel(filter)} articles={results} onClear={clear} />}
      <QuickAccessCards />
      <CategoryGrid counts={counts} />
      <div className="so-public-container so-help-split">
        <FeaturedGuides articles={featured} />
        <NeedMoreHelp />
      </div>
      <StatsStrip items={HELP_STATS} label="Help Center statistics" className="so-help-stats" />
      <HelpCta />
    </div>
  );
}
