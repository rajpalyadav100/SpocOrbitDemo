import { Link } from 'react-router-dom';
import { Play, Plus, Zap, type IconComponent } from '../../components/icons';

interface Action {
  label: string;
  to: string;
  icon: IconComponent;
  /** True when the action only makes sense once a website exists. */
  needsWebsite: boolean;
}

const ACTIONS: Action[] = [
  { label: 'Add Website', to: '/websites', icon: Plus, needsWebsite: false },
  { label: 'Run Scan', to: '/websites', icon: Play, needsWebsite: true },
];

/**
 * FE-DASH-001: shortcuts into the existing flows. Actions that need a website are disabled with a visible reason until one exists.
 * Plan limits and permissions are still enforced by the destination page and the API.
 */
export function QuickActions({ hasWebsites }: { hasWebsites: boolean | null }) {
  return (
    <section className="so-card so-dash__widget" aria-labelledby="dash-actions-title">
      <div className="so-dash__widget-head">
        <h3 id="dash-actions-title" className="so-dash__widget-title">
          <span className="so-dash__widget-icon" aria-hidden="true"><Zap /></span>
          Quick Actions
        </h3>
      </div>
      <ul className="so-dash__actions">
        {ACTIONS.map(({ label, to, icon: Icon, needsWebsite }) => {
          const blocked = needsWebsite && hasWebsites === false;
          return (
            <li key={label}>
              {blocked ? (
                <button type="button" className="so-dash__action" disabled aria-describedby="dash-actions-reason">
                  <Icon aria-hidden="true" /> {label}
                </button>
              ) : (
                <Link to={to} className="so-dash__action"><Icon aria-hidden="true" /> {label}</Link>
              )}
            </li>
          );
        })}
      </ul>
      {hasWebsites === false ? <p id="dash-actions-reason" className="so-text-muted so-small mb-0">Add a website to enable scans.</p> : null}
    </section>
  );
}
