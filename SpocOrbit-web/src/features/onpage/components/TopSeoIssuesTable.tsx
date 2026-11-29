import { Link } from 'react-router-dom';
import { Card } from '../../../components/Card';
import { ArrowRight } from '../../../components/icons';
import type { SeoOverviewSummary, SeoTopIssue } from '../../../types/seo';
import { formatNumber, formatPercent, humanizeRuleCode, withWebsite } from '../lib';

interface Props {
  websiteId: string;
  issues: SeoTopIssue[];
  summary: SeoOverviewSummary | null;
  loading: boolean;
}

export function TopSeoIssuesTable({ websiteId, issues, summary, loading }: Props) {
  return (
    <Card>
      <div className="so-onpage__card-head">
        <h3 className="so-card__title mb-0">Top On-Page SEO Issues</h3>
        <Link to={withWebsite('/seo', websiteId)} className="so-onpage__link">View all <ArrowRight size={14} /></Link>
      </div>
      {loading ? (
        <p className="so-text-muted mb-0">Loading issues…</p>
      ) : !summary ? (
        <div className="so-empty"><div className="so-empty__title">Not available yet</div><div className="so-text-muted">Issue totals appear after a crawl completes.</div></div>
      ) : issues.length === 0 ? (
        <div className="so-empty"><div className="so-empty__title">No SEO issues</div><div className="so-text-muted">No SEO issues were returned for this website.</div></div>
      ) : (
        <div className="so-table-scroll">
          <table className="so-table so-onpage__table" aria-label="Top on-page SEO issues">
            <thead>
              <tr>
                <th scope="col">Issue</th>
                <th scope="col" className="so-onpage__num">Pages Affected</th>
                <th scope="col" className="so-onpage__num">% of Pages</th>
              </tr>
            </thead>
            <tbody>
              {issues.map((i) => (
                <tr key={i.ruleCode}>
                  <td title={i.ruleCode}>{humanizeRuleCode(i.ruleCode)}</td>
                  <td className="so-onpage__num">{formatNumber(i.pagesAffected)}</td>
                  <td className="so-onpage__num">{formatPercent(i.percentageOfPages)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </Card>
  );
}
