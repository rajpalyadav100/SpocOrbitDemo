import { Link } from 'react-router-dom';
import { Card } from '../../../components/Card';
import { ArrowRight } from '../../../components/icons';
import { problemsPath } from '../../problems/lib/problemSearch';
import type { SeoOverviewSummary, SeoTopPage } from '../../../types/seo';
import { formatNumber, pagePath } from '../lib';

interface Props {
  websiteId: string;
  pages: SeoTopPage[];
  summary: SeoOverviewSummary | null;
  loading: boolean;
}

/** "View all" goes to the existing Problems page filtered to this website (no page-level screen exists). */
export function TopAffectedPages({ websiteId, pages, summary, loading }: Props) {
  return (
    <Card>
      <div className="so-onpage__card-head">
        <h3 className="so-card__title mb-0">Top Pages with Issues</h3>
        <Link to={problemsPath({ websiteId: [websiteId] })} className="so-onpage__link">View all <ArrowRight size={14} /></Link>
      </div>
      {loading ? (
        <p className="so-text-muted mb-0">Loading pages…</p>
      ) : !summary || pages.length === 0 ? (
        <div className="so-empty">
          <div className="so-empty__title">Not available</div>
          <div className="so-text-muted">{summary ? 'No page-level issue data was returned.' : 'Page data appears after a crawl completes.'}</div>
        </div>
      ) : (
        <div className="so-table-scroll">
          <table className="so-table so-onpage__table" aria-label="Top pages with issues">
            <thead>
              <tr>
                <th scope="col">Page URL</th>
                <th scope="col" className="so-onpage__num">Issues</th>
              </tr>
            </thead>
            <tbody>
              {pages.map((p) => (
                <tr key={p.url}>
                  <td className="so-onpage__wrap" title={p.url}>{pagePath(p.url)}</td>
                  <td className="so-onpage__num"><span className="so-onpage__count">{formatNumber(p.issueCount)}</span></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </Card>
  );
}
