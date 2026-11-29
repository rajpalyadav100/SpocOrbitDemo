import type { CrawlConfiguration, PostCrawlAnalysis } from '../../types/crawl';

/** DG-ON-XXX: analyses that can run automatically after each crawl, in run order (labels match the On-Page tabs). */
export const POST_CRAWL: Array<{ code: PostCrawlAnalysis; label: string; hint?: string }> = [
  { code: 'TechnicalSeo', label: 'Technical SEO & Indexability' },
  { code: 'Metadata', label: 'Metadata & Headings' },
  { code: 'ContentQuality', label: 'Content Quality' },
  { code: 'LinksImages', label: 'Links & Images' },
  { code: 'Sitemaps', label: 'Sitemaps' },
  { code: 'StructuredData', label: 'Structured Data' },
  { code: 'PagePerformance', label: 'Page Performance', hint: 'Slower, and counts toward your plan’s performance page limit.' },
  { code: 'Recommendations', label: 'Recommendations', hint: 'Generated after the analyses above finish.' },
];

/** Same as the backend default for a website that never chose: everything except Page Performance. */
export const DEFAULT_POST_CRAWL: PostCrawlAnalysis[] = POST_CRAWL.map((p) => p.code).filter((c) => c !== 'PagePerformance');

/** The website's selection, or the backend default when the API did not send one. */
export function effectivePostCrawl(config: CrawlConfiguration | null | undefined): PostCrawlAnalysis[] {
  return config?.postCrawlAnalyses ?? DEFAULT_POST_CRAWL;
}

/** Short summary for the configuration card, e.g. "7 of 8 analyses" or "Off". */
export function postCrawlSummary(selected: PostCrawlAnalysis[]): string {
  if (selected.length === 0) return 'Off';
  if (selected.length === POST_CRAWL.length) return 'All analyses';
  return `${selected.length} of ${POST_CRAWL.length} analyses`;
}
