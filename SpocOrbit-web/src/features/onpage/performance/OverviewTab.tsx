import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { getPerformanceOverview } from '../../../api/performanceApi';
import type { PerfMetric } from '../../../types/performance';
import { formatDateTime } from '../lib';
import { useRequest } from '../pageFacts/hooks';
import { MeasurementBadge, MetricCard, MetricCell, PerfEmpty, PerfSkeleton, RatingChip, ScoreGauge } from './PerfBits';
import { PerfTrendChart } from './PerfTrendChart';
import { PERF_RANGES, contextText, rangeOf, ratingOf, type PerfTabProps } from './lib';

// FE-ON-012-F1.1: performance dashboard. Every figure comes from GET overview; the browser only lays it out.

function CwvTable({ title, rows }: { title: string; rows: PerfMetric[] }) {
  return (
    <div className="so-pp__split">
      <h4 className="so-pp__subtitle">{title}</h4>
      {rows.length === 0 ? (
        <p className="so-text-muted so-small">No {title.toLowerCase()} measurements available.</p>
      ) : (
        <div className="so-table-scroll">
          <table className="so-table" aria-label={`Core Web Vitals, ${title}`}>
            <thead><tr><th scope="col">Metric</th><th scope="col">Device</th><th scope="col">Source</th><th scope="col">Value</th><th scope="col">Rating</th></tr></thead>
            <tbody>
              {rows.map((m, i) => (
                <tr key={`${m.name}-${m.device}-${m.source}-${i}`}>
                  <th scope="row">{m.name}</th>
                  <td>{m.device ?? '—'}</td>
                  <td>{m.source ?? '—'}</td>
                  <td><MetricCell metric={m} /></td>
                  <td><RatingChip rating={ratingOf(m)} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

export function OverviewTab({ websiteId, auditId, params, update, version }: PerfTabProps) {
  const range = rangeOf(params.get('range'));
  const req = useRequest(`overview|${websiteId}|${auditId ?? ''}|${range}|${version}`, (signal) => getPerformanceOverview(websiteId, auditId, range, signal), true);

  if (req.loading && !req.data) {
    return (
      <div className="so-pp__stack" aria-busy="true">
        <div className="so-pp__metrics">{['Performance Score', 'LCP', 'INP', 'CLS'].map((l) => <MetricCard key={l} label={l} metric={null} loading />)}</div>
        <PerfSkeleton label="Loading performance dashboard" />
      </div>
    );
  }
  if (req.error) return <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>;
  const o = req.data;
  if (!o) return null;
  if (!o.auditId) {
    return <PerfEmpty title="No performance data yet">Run a performance audit to measure page score and Core Web Vitals.</PerfEmpty>;
  }

  const lab = o.cwvComparison.filter((m) => m.measurementType === 'Lab');
  const field = o.cwvComparison.filter((m) => m.measurementType === 'Field');

  return (
    <div className="so-pp__stack">
      {o.partial && <Alert variant="info">The provider returned only part of the data for this audit. Metrics it did not return are shown as Unavailable.</Alert>}

      <section aria-label="Performance summary" className="so-pp__metrics">
        <div className="so-pp__metric" role="group" aria-label="Performance Score">
          <div className="so-pp__metric-label">Performance Score</div>
          <ScoreGauge metric={o.score} />
          {o.score.value !== null && (
            <>
              <div className="so-small so-text-muted">{contextText(o.score)}</div>
              <div className="so-small so-text-muted"><MeasurementBadge type={o.score.measurementType} /> {o.score.measuredAt ? `Measured ${formatDateTime(o.score.measuredAt)}` : ''}</div>
            </>
          )}
        </div>
        <MetricCard label="LCP" metric={o.lcp} />
        <MetricCard label="INP" metric={o.inp} />
        <MetricCard label="CLS" metric={o.cls} />
      </section>

      <Card>
        <div className="so-pp__cardhead">
          <h3 className="so-card__title">Performance Score Trend</h3>
          <label className="so-pp__inline">
            <span className="visually-hidden">Trend date range</span>
            <select className="so-crawl__select" value={range} onChange={(e) => update({ range: e.target.value })}>
              {PERF_RANGES.map((r) => <option key={r.value} value={r.value}>{r.label}</option>)}
            </select>
          </label>
        </div>
        <PerfTrendChart title="Performance score trend" description="Performance score by device and measurement source" series={o.scoreTrend} />
      </Card>

      <Card>
        <h3 className="so-card__title">Core Web Vitals (Current)</h3>
        <p className="so-text-muted so-small">Lab (simulated test) and Field (real users) are different measurements and are shown separately.</p>
        <div className="so-pp__two">
          <CwvTable title="Lab" rows={lab} />
          <CwvTable title="Field" rows={field} />
        </div>
      </Card>

      <div className="so-pp__two">
        <Card>
          <h3 className="so-card__title">Performance by Device</h3>
          {o.byDevice.length === 0 ? <p className="so-text-muted">No device data available.</p> : (
            <ul className="so-pp__list">
              {o.byDevice.map((d) => <li key={d.device}><strong>{d.device}</strong>: score {d.score === null ? <span className="so-pp__na">Unavailable</span> : d.score} · {d.pages.toLocaleString()} pages</li>)}
            </ul>
          )}
        </Card>
        <Card>
          <h3 className="so-card__title">Performance by Source</h3>
          {o.bySource.length === 0 ? <p className="so-text-muted">No source data available.</p> : (
            <ul className="so-pp__list">
              {o.bySource.map((s) => <li key={`${s.source}-${s.measurementType}`}><strong>{s.source}</strong> <MeasurementBadge type={s.measurementType} /> · {s.pages.toLocaleString()} pages ({s.percent}%)</li>)}
            </ul>
          )}
        </Card>
      </div>

      <div className="so-pp__two">
        <Card>
          <h3 className="so-card__title">Key Insights</h3>
          {o.insights.length === 0 ? <p className="so-text-muted">No insights available for this audit.</p> : (
            <ul className="so-pp__list">
              {o.insights.map((i, n) => <li key={n}><strong>{i.severity}:</strong> {i.text}</li>)}
            </ul>
          )}
        </Card>
        <Card>
          <h3 className="so-card__title">Quick Actions</h3>
          <div className="so-pp__actions">
            <Button type="button" onClick={() => update({ tab: 'pages' })}>View Pages</Button>
            <Button type="button" onClick={() => update({ tab: 'recommendations' })}>View Improvement Recommendations</Button>
            {o.canGenerateReport && <Button type="button" onClick={() => update({ tab: 'reports' })}>Generate Report</Button>}
            {o.scheduleSupported && <Button type="button" onClick={() => update({ tab: 'schedule' })}>Schedule Audit</Button>}
          </div>
        </Card>
      </div>
    </div>
  );
}
