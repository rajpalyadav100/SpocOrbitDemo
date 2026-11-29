import { Link } from 'react-router-dom';
import { Gauge } from '../../components/icons';
import type { DashboardWebsiteHealth, WidgetState } from '../../types/dashboard';
import { WidgetFrame } from './WidgetFrame';
import { HEALTH_BANDS, healthBand, fmtCount, type HealthBand } from './dashboardUtils';

const R = 54;
const ARC = Math.PI * R; // half circle length

/** FE-DASH-001: average of the latest per-website scores, plus how many websites fall in each band. */
export function SeoHealthCard({ state, onRetry }: { state: WidgetState<DashboardWebsiteHealth[] | null>; onRetry: () => void }) {
  const rows = state.data ?? [];
  const scored = rows.filter((r) => typeof r.score === 'number' && Number.isFinite(r.score)) as (DashboardWebsiteHealth & { score: number })[];
  const average = scored.length > 0 ? Math.round(scored.reduce((a, r) => a + r.score, 0) / scored.length) : null;
  const counts: Record<HealthBand, number> = { good: 0, needs: 0, issues: 0, critical: 0 };
  scored.forEach((r) => { counts[healthBand(r.score)] += 1; });
  const available = state.data !== null;

  return (
    <WidgetFrame
      id="health"
      title="SEO Health Score"
      icon={Gauge}
      status={state.status}
      error={state.error}
      onRetry={onRetry}
      action={<Link to="/on-page-seo" className="so-link so-small">View details</Link>}
    >
      <div className="so-dash__health">
        <div className="so-dash__gauge" role="img" aria-label={average === null ? 'SEO health score: no data yet' : `SEO health score ${average} out of 100`}>
          <svg viewBox="0 0 140 80" aria-hidden="true" focusable="false">
            <path d="M16 70 A54 54 0 0 1 124 70" className="so-dash__gauge-track" />
            {average !== null ? (
              <path d="M16 70 A54 54 0 0 1 124 70" className="so-dash__gauge-value" strokeDasharray={`${(ARC * average) / 100} ${ARC}`} />
            ) : null}
          </svg>
          <div className="so-dash__gauge-text">
            <span className="so-dash__gauge-score">{average === null ? 0 : average}</span>
            <span className="so-dash__gauge-max">/100</span>
          </div>
          {average === null ? <span className="so-dash__gauge-note">No data yet</span> : null}
        </div>
        <ul className="so-dash__legend">
          {HEALTH_BANDS.map((b) => (
            <li key={b.key}>
              <span className={`so-dash__dot so-dash__dot--${b.key}`} aria-hidden="true" />
              <span>{b.label} ({b.range})</span>
              <strong>{available ? fmtCount(counts[b.key]) : '—'}</strong>
            </li>
          ))}
        </ul>
      </div>
      {!available ? <p className="so-text-muted so-small mb-0">Health scores are unavailable for this many websites. Open On-Page SEO for per-website scores.</p> : null}
    </WidgetFrame>
  );
}
