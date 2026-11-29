import { Pencil, Settings } from '../../../components/icons';
import type { CrawlConfiguration } from '../../../types/crawl';
import { bytesToMb, formatNumber, secondsToMinutes } from '../lib';
import { POST_CRAWL, effectivePostCrawl, postCrawlSummary } from '../postCrawl';
import { CrawlCard } from './CrawlCard';

interface Props {
  config: CrawlConfiguration | null;
  /** FE-CRAWL-LIMIT-001: effective plan pages-per-website limit from the backend; undefined = not reported, null = unlimited. */
  pageLimit?: number | null;
  loading: boolean;
  error: string | null;
  onEdit: () => void;
}

/** Effective, server-enforced limits. Editing opens the config dialog. */
export function CrawlConfigPanel({ config, pageLimit, loading, error, onEdit }: Props) {
  const l = config?.limits;
  const rows: Array<[string, string]> = l
    ? [
        ...(pageLimit !== undefined ? [['Plan limit', pageLimit === null ? 'Unlimited pages per website' : `${formatNumber(pageLimit)} pages per website`] as [string, string]] : []),
        ['Max Pages', formatNumber(l.maxPages)],
        ['Max Depth', String(l.maxDepth)],
        ['Time Limit', `${secondsToMinutes(l.timeLimitSeconds)} min`],
        ['Max Page Size', `${bytesToMb(l.maxPageSizeBytes)} MB`],
        ['Concurrency', `${l.maxConcurrency} threads`],
        ['Rate Limit (per host)', `${l.requestsPerHostSecond} req/sec`],
      ]
    : [];
  // DG-ON-XXX: which On-Page analyses start automatically after each crawl (changed with Edit).
  const postCrawl = config ? effectivePostCrawl(config) : [];
  const postCrawlLabels = POST_CRAWL.filter((p) => postCrawl.includes(p.code)).map((p) => p.label).join(', ');
  return (
    <CrawlCard
      title="Crawl Configuration"
      icon={Settings}
      loading={loading}
      error={error}
      action={config && <button type="button" className="so-crawl__edit" onClick={onEdit}><Pencil size={14} />Edit</button>}
    >
      <dl className="so-crawl__dl">
        {rows.map(([k, v]) => (
          <div key={k}><dt>{k}</dt><dd>{v}</dd></div>
        ))}
        {config && (
          <div>
            <dt>Run after each crawl</dt>
            <dd title={postCrawlLabels || 'No analyses run automatically'}>{postCrawlSummary(postCrawl)}</dd>
          </div>
        )}
      </dl>
    </CrawlCard>
  );
}
