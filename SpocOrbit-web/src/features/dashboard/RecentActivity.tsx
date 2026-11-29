import { Link } from 'react-router-dom';
import { Activity, CircleX, Clock, CircleCheck } from '../../components/icons';
import type { DashboardActivityItem, DashboardScans, WidgetState } from '../../types/dashboard';
import { WidgetFrame } from './WidgetFrame';
import { formatDateTime } from './dashboardUtils';

const ICON = { 'scan-completed': CircleCheck, 'scan-failed': CircleX, 'scan-started': Activity } as const;

/** FE-DASH-001: newest scan events. Only concise text and a timestamp are shown, never raw payloads. */
export function RecentActivity({ state, onRetry }: { state: WidgetState<DashboardScans | null>; onRetry: () => void }) {
  // Three newest events keep the card the same height as its neighbours.
  const items: DashboardActivityItem[] = (state.data?.recent ?? []).slice(0, 3);
  return (
    <WidgetFrame
      id="activity"
      title="Recent Activity"
      icon={Clock}
      status={state.status}
      error={state.error}
      onRetry={onRetry}
      action={<Link to="/history" className="so-link so-small">View All</Link>}
    >
      {items.length === 0 ? (
        <div className="so-empty">
          <div className="so-empty__title">No recent activity</div>
          <p className="so-text-muted mb-0">{state.data === null ? 'Activity is unavailable for this many websites.' : 'Scan results will appear here.'}</p>
        </div>
      ) : (
        <ul className="so-dash__activity">
          {items.map((it) => {
            const Icon = ICON[it.kind];
            return (
              <li key={it.id}>
                <span className={`so-dash__activity-icon so-dash__activity-icon--${it.kind}`} aria-hidden="true"><Icon /></span>
                <span className="so-dash__activity-text">{it.text}</span>
                <time dateTime={it.at} className="so-text-muted so-small">{formatDateTime(it.at)}</time>
              </li>
            );
          })}
        </ul>
      )}
    </WidgetFrame>
  );
}
