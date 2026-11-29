import { useState } from 'react';
import { ChartColumn } from '../../components/icons';
import type { DashboardRange, DashboardTrendPoint, WidgetState } from '../../types/dashboard';
import { WidgetFrame } from './WidgetFrame';
import { formatDay, niceMax } from './dashboardUtils';

const W = 560;
const H = 190;
const PAD = { l: 34, r: 12, t: 10, b: 24 };

/** FE-DASH-001: line chart of the API's issue totals per snapshot date. Points are never invented. */
export function IssuesTrendCard({ state, range, onRetry }: { state: WidgetState<DashboardTrendPoint[] | null>; range: DashboardRange; onRetry: () => void }) {
  const [active, setActive] = useState<number | null>(null);
  const points = state.data ?? [];
  const max = niceMax(Math.max(0, ...points.map((p) => p.total)));
  const innerW = W - PAD.l - PAD.r;
  const innerH = H - PAD.t - PAD.b;
  const x = (i: number) => PAD.l + (points.length <= 1 ? innerW / 2 : (innerW * i) / (points.length - 1));
  const y = (v: number) => PAD.t + innerH - (innerH * v) / max;
  const ticks = [0, 0.25, 0.5, 0.75, 1].map((f) => Math.round(max * f));
  const labelEvery = Math.max(1, Math.ceil(points.length / 7));
  const first = points[0];
  const last = points[points.length - 1];
  const summary = points.length === 0
    ? `Issues trend for the last ${range} days: no history.`
    : `Issues trend for the last ${range} days: ${points.length} snapshots, from ${first.total} on ${formatDay(first.date)} to ${last.total} on ${formatDay(last.date)}.`;

  return (
    <WidgetFrame id="trend" title={`Issues Trend (Last ${range} Days)`} icon={ChartColumn} status={state.status} error={state.error} onRetry={onRetry}>
      <div className="so-dash__chart">
        <svg viewBox={`0 0 ${W} ${H}`} role="img" aria-label={summary} focusable="false">
          {ticks.map((t) => (
            <g key={t}>
              <line x1={PAD.l} x2={W - PAD.r} y1={y(t)} y2={y(t)} className="so-dash__grid" />
              <text x={PAD.l - 6} y={y(t) + 3} textAnchor="end" className="so-dash__axis">{t}</text>
            </g>
          ))}
          {points.length > 1 ? (
            <polyline className="so-dash__line" fill="none" points={points.map((p, i) => `${x(i)},${y(p.total)}`).join(' ')} />
          ) : null}
          {points.map((p, i) => (
            <g key={p.date}>
              {i % labelEvery === 0 ? <text x={x(i)} y={H - 6} textAnchor="middle" className="so-dash__axis">{formatDay(p.date)}</text> : null}
              <circle
                cx={x(i)} cy={y(p.total)} r={active === i ? 5 : 3.5} className="so-dash__point" tabIndex={0}
                aria-label={`${formatDay(p.date)}: ${p.total} issues`}
                onMouseEnter={() => setActive(i)} onMouseLeave={() => setActive(null)}
                onFocus={() => setActive(i)} onBlur={() => setActive(null)}
              />
            </g>
          ))}
          {active !== null && points[active] ? (
            <g className="so-dash__tip" pointerEvents="none">
              <rect x={Math.min(Math.max(x(active) - 50, PAD.l), W - PAD.r - 100)} y={Math.max(y(points[active].total) - 38, 0)} width="100" height="30" rx="6" />
              <text x={Math.min(Math.max(x(active), PAD.l + 50), W - PAD.r - 50)} y={Math.max(y(points[active].total) - 20, 14)} textAnchor="middle">
                {formatDay(points[active].date)}: {points[active].total}
              </text>
            </g>
          ) : null}
        </svg>
        {points.length === 0 ? (
          <div className="so-dash__chart-empty">
            <div className="so-empty__title">No issue history yet</div>
            <p className="so-text-muted so-small mb-0">{state.data === null ? 'Trend data is unavailable for this many websites.' : 'Run a scan to start building a trend for this period.'}</p>
          </div>
        ) : null}
      </div>
      <p className="so-dash__legend-inline"><span className="so-dash__dot so-dash__dot--line" aria-hidden="true" /> Open issues per snapshot</p>
    </WidgetFrame>
  );
}
