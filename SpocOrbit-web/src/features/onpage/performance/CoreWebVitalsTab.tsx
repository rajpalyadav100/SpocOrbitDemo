import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { getPerformanceCwv, listPerformancePages } from '../../../api/performanceApi';
import type { PerfCwvName, PerfMetric, PerfPageRow } from '../../../types/performance';
import { formatDateTime, pagePath } from '../lib';
import { FactsPagination, FilterSelect } from '../pageFacts/Controls';
import { useRequest } from '../pageFacts/hooks';
import { MeasurementBadge, MetricCard, MetricCell, PerfEmpty, PerfSkeleton, RatingChip } from './PerfBits';
import { PerfTrendChart } from './PerfTrendChart';
import { PERF_CWV, PERF_DEVICES, PERF_MEASUREMENTS, PERF_RANGES, performanceDetailPath, perfPageNumber, rangeOf, type PerfTabProps } from './lib';

// FE-ON-012-F1.3: dedicated Core Web Vitals screen. Cards and trends come from GET core-web-vitals; the Per Page view lists the
// server's page rows. One trend per metric, one line per device + measurement + source: incompatible measurements are never combined.

const METRIC_OF: Record<PerfCwvName, (r: PerfPageRow) => PerfMetric> = { LCP: (r) => r.lcp, INP: (r) => r.inp, CLS: (r) => r.cls };
const isCwv = (v: string | null): v is PerfCwvName => PERF_CWV.some((m) => m === v);

/** Start of the selected range as an ISO date; only a filter value for the server, not a calculation on provider data. */
function rangeFrom(range: string): string {
  const days = range === '90d' ? 90 : range === '30d' ? 30 : 7;
  return new Date(Date.now() - days * 86_400_000).toISOString().slice(0, 10);
}

export function CoreWebVitalsTab({ websiteId, auditId, params, update, version }: PerfTabProps) {
  const view = params.get('view') === 'page' ? 'page' : 'all';
  const range = rangeOf(params.get('range'));
  const device = PERF_DEVICES.find((d) => d === params.get('device'));
  const type = PERF_MEASUREMENTS.find((t) => t === params.get('type'));
  const pageId = params.get('pageId') ?? undefined;
  const metricParam = params.get('series');
  const metric: PerfCwvName = isCwv(metricParam) ? metricParam : 'LCP';
  const page = perfPageNumber(params);

  const cwv = useRequest(`cwv|${websiteId}|${params.toString()}|${version}`, (signal) =>
    getPerformanceCwv(websiteId, { auditId, pageId, device, measurementType: type, from: rangeFrom(range) }, signal), true);
  const pages = useRequest(view === 'page' ? `cwvpages|${websiteId}|${params.toString()}|${version}` : null, (signal) =>
    listPerformancePages(websiteId, { auditId, device, measurementType: type, metric, pageNumber: page, pageSize: 10 }, signal), true);

  const set = (k: string, v: string) => update({ [k]: v || undefined, page: undefined });
  const d = cwv.data;

  return (
    <div className="so-pp__stack">
      <Card>
        <div className="so-pp__filters" role="group" aria-label="Core Web Vitals filters">
          <FilterSelect label="View" value={view} options={[{ value: 'all', label: 'All Pages' }, { value: 'page', label: 'Per Page' }]} onChange={(v) => set('view', v === 'all' ? '' : v)} />
          <FilterSelect label="Device" value={device ?? ''} options={[{ value: '', label: 'Mobile & Desktop' }, ...PERF_DEVICES.map((v) => ({ value: v, label: v }))]} onChange={(v) => set('device', v)} />
          <FilterSelect label="Measurement" value={type ?? ''} options={[{ value: '', label: 'Lab & Field (separate)' }, ...PERF_MEASUREMENTS.map((v) => ({ value: v, label: v }))]} onChange={(v) => set('type', v)} />
          <FilterSelect label="Date range" value={range} options={PERF_RANGES.map((r) => ({ value: r.value, label: r.label }))} onChange={(v) => set('range', v)} />
          {pageId && <Button type="button" onClick={() => set('pageId', '')}>Clear page filter</Button>}
        </div>
      </Card>

      {cwv.error && <Alert variant="error">{cwv.error} <Button type="button" onClick={() => cwv.reload()}>Retry</Button></Alert>}
      {cwv.loading && !d && <PerfSkeleton label="Loading Core Web Vitals" />}

      {d && (
        <>
          <section aria-label="Core Web Vitals summary" className="so-pp__metrics so-pp__metrics--3">
            {PERF_CWV.map((m) => <MetricCard key={m} label={m} metric={d.cards[m]} />)}
          </section>

          <Card>
            <div className="so-pp__cardhead">
              <h3 className="so-card__title">Core Web Vitals Trend</h3>
              <div role="radiogroup" aria-label="Metric for the trend chart" className="so-pp__seg">
                {PERF_CWV.map((m) => (
                  <button key={m} type="button" role="radio" aria-checked={m === metric} className={`so-pp__seg-btn${m === metric ? ' is-active' : ''}`} onClick={() => update({ series: m })}>{m}</button>
                ))}
              </div>
            </div>
            <PerfTrendChart title={`${metric} trend`} description={`${metric} trend by device, measurement type and source`} series={d.trends[metric] ?? []} />
          </Card>
        </>
      )}

      {view === 'page' && (
        <Card>
          <h3 className="so-card__title">{metric} by Page</h3>
          {pages.error && <Alert variant="error">{pages.error} <Button type="button" onClick={() => pages.reload()}>Retry</Button></Alert>}
          {pages.loading && !pages.data && <PerfSkeleton label="Loading page breakdown" />}
          {pages.data && pages.data.items.length === 0 && <PerfEmpty title="No pages available">No page-level {metric} measurements were returned.</PerfEmpty>}
          {pages.data && pages.data.items.length > 0 && (
            <>
              <div className="so-table-scroll">
                <table className="so-table" aria-label={`${metric} by page`}>
                  <thead><tr><th scope="col">Page URL</th><th scope="col">{metric}</th><th scope="col">Rating</th><th scope="col">Source</th><th scope="col">Device</th><th scope="col">Measurement Type</th><th scope="col">Measured</th><th scope="col">Actions</th></tr></thead>
                  <tbody>
                    {pages.data.items.map((r) => {
                      const m = METRIC_OF[metric](r);
                      return (
                        <tr key={r.pageId}>
                          <td><Link to={performanceDetailPath(r.pageId, websiteId, auditId)} title={r.url}>{pagePath(r.url)}</Link></td>
                          <td><MetricCell metric={m} /></td>
                          <td><RatingChip rating={m.rating} /></td>
                          <td>{m.source ?? '—'}</td>
                          <td>{m.device ?? '—'}</td>
                          <td><MeasurementBadge type={m.measurementType} /></td>
                          <td>{formatDateTime(m.measuredAt)}</td>
                          <td><Link to={performanceDetailPath(r.pageId, websiteId, auditId)} className="btn so-btn" aria-label={`View details for ${pagePath(r.url)}`}>View Details</Link></td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
              <FactsPagination page={page} pageSize={pages.data.pageSize} totalCount={pages.data.totalCount} noun="pages" onPage={(n) => update({ page: n === 1 ? undefined : String(n) })} />
            </>
          )}
        </Card>
      )}
    </div>
  );
}
