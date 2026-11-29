import type { CrawlPostRunModule, PostCrawlModuleStatus } from '../../../types/crawl';
import { POST_CRAWL } from '../postCrawl';
import { formatDateTime, postCrawlStatusLabel } from '../lib';

interface Props {
  modules: CrawlPostRunModule[];
  /** Compact strip (Overview, Crawl History rows): modules that were not selected are left out. */
  compact?: boolean;
  /** Accessible name of the list. */
  label?: string;
}

/**
 * GAP-08: one row per post-crawl module in `POST_CRAWL` run order with its status pill, reason and finish time.
 * A module the API does not list is shown as not selected (hidden in the compact strip).
 */
export function PostCrawlModuleList({ modules, compact = false, label = 'Post-crawl analyses' }: Props) {
  const byCode = new Map(modules.map((m) => [m.module, m]));
  const rows = POST_CRAWL.map(({ code, label: name }) => {
    const m = byCode.get(code);
    const status: PostCrawlModuleStatus = m?.status ?? 'NotSelected';
    return { code, name, status, m };
  }).filter((r) => !compact || r.status !== 'NotSelected');

  return (
    <ul className={`so-crawl__postruns${compact ? ' so-crawl__postruns--compact' : ''}`} aria-label={label}>
      {rows.map(({ code, name, status, m }) => (
        <li key={code} className="so-crawl__postrun">
          <div className="so-crawl__postrun-head">
            <span className="so-crawl__postrun-label">{name}</span>
            <span className={`so-onpage__pill so-onpage__pill--${status.toLowerCase()}`}>{postCrawlStatusLabel(status)}</span>
          </div>
          {m && (m.reason || m.finishedAt) && (
            <div className="so-crawl__postrun-meta so-text-muted">
              {m.reason && <span>{m.reason}</span>}
              {m.finishedAt && <time dateTime={m.finishedAt}>{formatDateTime(m.finishedAt)}</time>}
            </div>
          )}
        </li>
      ))}
    </ul>
  );
}
