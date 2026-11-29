import { Link } from 'react-router-dom';
import { Card } from '../../../components/Card';
import { ArrowRight, CircleX, Info, TriangleAlert, type IconComponent } from '../../../components/icons';
import type { SeoOverviewSummary, SeoTopIssue } from '../../../types/seo';
import { formatDateTime, humanizeRuleCode, withWebsite } from '../lib';

interface Props {
  websiteId: string;
  /** Rule-level issues from the overview (rule, severity, pages affected). */
  topIssues: SeoTopIssue[];
  /** When the crawl that found them completed. */
  foundAt: string | null;
  summary: SeoOverviewSummary | null;
  loading: boolean;
}

/** The design labels severity High / Medium / Low; the backend values (Error / Warning / Info) stay in the tooltip. */
const SEVERITY: Record<string, { icon: IconComponent; tone: string; label: string; rank: number }> = {
  Error: { icon: CircleX, tone: 'error', label: 'High', rank: 0 },
  Warning: { icon: TriangleAlert, tone: 'warning', label: 'Medium', rank: 1 },
  Info: { icon: Info, tone: 'info', label: 'Low', rank: 2 },
};

/** The design shows the three that matter most; View all opens the full list. */
const VISIBLE = 3;

const byPagesDesc = (a: SeoTopIssue, b: SeoTopIssue) => b.pagesAffected - a.pagesAffected;

/** One issue per severity (the most affected page count), worst first, like the design; spare slots go to the next most affected. */
function pickIssues(issues: SeoTopIssue[]): SeoTopIssue[] {
  const sorted = [...issues].sort(byPagesDesc);
  const picked = Object.keys(SEVERITY)
    .map((sev) => sorted.find((i) => i.severity === sev))
    .filter((i): i is SeoTopIssue => !!i);
  for (const i of sorted) if (picked.length < VISIBLE && !picked.includes(i)) picked.push(i);
  return picked.sort((a, b) => (SEVERITY[a.severity]?.rank ?? 3) - (SEVERITY[b.severity]?.rank ?? 3) || byPagesDesc(a, b)).slice(0, VISIBLE);
}

export function RecentIssues({ websiteId, topIssues, foundAt, summary, loading }: Props) {
  const items = pickIssues(topIssues);
  return (
    <Card>
      <div className="so-onpage__card-head">
        <h3 className="so-card__title mb-0">Recent Issues</h3>
        <Link to={withWebsite('/seo', websiteId)} className="so-onpage__link">View all <ArrowRight size={14} /></Link>
      </div>
      {loading ? (
        <p className="so-text-muted mb-0">Loading issues…</p>
      ) : !summary || items.length === 0 ? (
        <div className="so-empty">
          <div className="so-empty__title">{summary ? 'No SEO issues' : 'Not available yet'}</div>
          <div className="so-text-muted">{summary ? 'No SEO issues were returned for this website.' : 'Findings appear after a crawl completes.'}</div>
        </div>
      ) : (
        <ul className="so-onpage__issues">
          {items.map((i) => {
            const sev = SEVERITY[i.severity] ?? SEVERITY.Info;
            return (
              <li key={i.ruleCode}>
                <span className={`so-onpage__issue-icon so-onpage__issue-icon--${sev.tone}`} aria-hidden="true"><sev.icon size={16} /></span>
                <span className="so-onpage__issue-name" title={i.ruleCode}>
                  <span className="so-onpage__issue-title">
                    {humanizeRuleCode(i.ruleCode)} on {i.pagesAffected} page{i.pagesAffected === 1 ? '' : 's'}
                  </span>
                </span>
                <span className={`so-onpage__sev so-onpage__sev--${sev.tone}`} title={`Severity: ${i.severity}`}>{sev.label}</span>
                <time className="so-onpage__issue-date" dateTime={foundAt ?? undefined}>{formatDateTime(foundAt)}</time>
              </li>
            );
          })}
        </ul>
      )}
    </Card>
  );
}
