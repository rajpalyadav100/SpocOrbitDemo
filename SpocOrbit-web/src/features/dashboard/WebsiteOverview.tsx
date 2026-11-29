import { Link } from 'react-router-dom';
import { Globe, Plus } from '../../components/icons';
import type { Website } from '../../types/website';
import type { ProblemOverview } from '../../types/problems';
import type { DashboardWebsiteHealth, WidgetState } from '../../types/dashboard';
import { WidgetFrame } from './WidgetFrame';
import { UNAVAILABLE, fmtCount, formatDate } from './dashboardUtils';

const MAX_ROWS = 5;

function statusOf(w: Website): { label: string; tone: 'ok' | 'warn' | 'off' } {
  if (w.status === 'Paused') return { label: 'Paused', tone: 'off' };
  if (w.verificationStatus === 'Verified') return { label: 'Ready', tone: 'ok' };
  if (w.verificationStatus === 'Failed') return { label: 'Verification failed', tone: 'warn' };
  return { label: 'Pending verification', tone: 'warn' };
}

/** Open issues for a website, only when the overview proves it (listed, or the list of affected websites is complete). */
function openIssues(id: string, overview: ProblemOverview | null): number | null {
  if (!overview) return null;
  const hit = overview.topWebsites.find((t) => t.websiteId === id);
  if (hit) return hit.total;
  return overview.topWebsites.length >= overview.websitesWithProblems ? 0 : null;
}

interface Props {
  websites: WidgetState<Website[]>;
  health: WidgetState<DashboardWebsiteHealth[] | null>;
  problems: WidgetState<ProblemOverview>;
  onRetry: () => void;
}

/** FE-DASH-001: first few websites with their latest scan, score, open issues and status. */
export function WebsiteOverview({ websites, health, problems, onRetry }: Props) {
  const list = (websites.data ?? []).filter((w) => w.status !== 'Archived');
  const healthById = new Map((health.data ?? []).map((h) => [h.websiteId, h]));
  const overview = problems.status === 'ready' ? problems.data : null;
  const rows = list.slice(0, MAX_ROWS);

  return (
    <WidgetFrame
      id="websites"
      title="Website Overview"
      icon={Globe}
      status={websites.status}
      error={websites.error}
      onRetry={onRetry}
      action={list.length > MAX_ROWS ? <Link to="/websites" className="so-link so-small">View all ({list.length})</Link> : null}
    >
      {list.length === 0 ? (
        <div className="so-empty">
          <div className="so-empty__title">No website data yet</div>
          <p className="so-text-muted">Add a website to start monitoring SEO performance.</p>
          <Link to="/websites" className="btn so-btn so-btn-primary"><Plus aria-hidden="true" /> Add Website</Link>
        </div>
      ) : (
        <div className="so-table-scroll">
          <table className="so-table">
            <caption className="visually-hidden">Monitored websites</caption>
            <thead>
              <tr><th scope="col">Website</th><th scope="col">Last Scan</th><th scope="col">Health Score</th><th scope="col">Open Issues</th><th scope="col">Status</th></tr>
            </thead>
            <tbody>
              {rows.map((w) => {
                const h = healthById.get(w.id);
                const st = statusOf(w);
                return (
                  <tr key={w.id}>
                    <td><Link to={`/websites/${w.id}/problems`} className="so-link">{w.url.replace(/^https?:\/\//, '').replace(/\/$/, '') || w.name}</Link></td>
                    <td>{health.status === 'ready' ? formatDate(h?.lastScanAt) : UNAVAILABLE}</td>
                    <td>{health.status === 'ready' && h?.score !== null && h?.score !== undefined ? h.score : UNAVAILABLE}</td>
                    <td>{fmtCount(openIssues(w.id, overview))}</td>
                    <td><span className={`so-dash__status so-dash__status--${st.tone}`}>{st.label}</span></td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </WidgetFrame>
  );
}
