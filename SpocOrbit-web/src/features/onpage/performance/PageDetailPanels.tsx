import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Dialog } from '../../../components/Dialog';
import { getPerformancePageHistory, getPerformancePageMetrics, listPerformancePageIssues } from '../../../api/performanceApi';
import type { PerfIssue, PerfMetric, PerfMetricName, PerfPageDetail } from '../../../types/performance';
import { formatDateTime } from '../lib';
import { useRequest } from '../pageFacts/hooks';
import { MeasurementBadge, MetricCard, MetricCell, PerfEmpty, PerfSkeleton, PriorityChip, RatingChip, ScoreGauge } from './PerfBits';
import { PerfTrendChart } from './PerfTrendChart';
import { contextText, isUnavailable, perfLabel, performanceDetailPath, unavailableText } from './lib';

// FE-ON-012-F1.4: the five tabs of the page detail screen. Each tab loads only when it is the active one.

interface Ctx { websiteId: string; auditId?: string; pageId: string; version: number }

const ALL_METRICS: ReadonlyArray<PerfMetricName> = ['Score', 'LCP', 'INP', 'CLS', 'FCP', 'TTFB', 'SpeedIndex', 'TBT'];

export function DetailOverview({ detail }: { detail: PerfPageDetail }) {
  return (
    <div className="so-pp__stack">
      <section aria-label="Page performance summary" className="so-pp__metrics">
        <div className="so-pp__metric" role="group" aria-label="Page performance score">
          <div className="so-pp__metric-label">Page Score</div>
          <ScoreGauge metric={detail.score} />
        </div>
        <MetricCard label="LCP" metric={detail.lcp} />
        <MetricCard label="INP" metric={detail.inp} />
        <MetricCard label="CLS" metric={detail.cls} />
        <MetricCard label="TBT (lab proxy for INP)" metric={detail.tbt} />
      </section>
      <div className="so-pp__two">
        <Card>
          <h3 className="so-card__title">Page Info</h3>
          <dl className="so-rec__facts">
            <div className="so-rec__fact"><dt>Page URL</dt><dd>{detail.url}</dd></div>
            <div className="so-rec__fact"><dt>Title</dt><dd>{detail.title ?? <span className="so-pp__na">Unavailable</span>}</dd></div>
            <div className="so-rec__fact"><dt>Meta description</dt><dd>{detail.metaDescription ?? <span className="so-pp__na">Unavailable</span>}</dd></div>
            <div className="so-rec__fact"><dt>Device</dt><dd>{detail.device ?? '—'}</dd></div>
            <div className="so-rec__fact"><dt>Source</dt><dd>{detail.source ?? '—'}</dd></div>
            <div className="so-rec__fact"><dt>Measurement type</dt><dd><MeasurementBadge type={detail.measurementType} /></dd></div>
            <div className="so-rec__fact"><dt>Measured</dt><dd>{formatDateTime(detail.measuredAt)}</dd></div>
          </dl>
        </Card>
        <Card>
          <h3 className="so-card__title">Performance Trend (This Page)</h3>
          <PerfTrendChart title="Page performance trend" description="Performance trend for this page by device and measurement source" series={detail.trend} />
        </Card>
      </div>
    </div>
  );
}

const valueOnly = (m: PerfMetric): string => (m.value === null ? 'Unavailable' : String(Math.round(m.value * 1000) / 1000));

export function DetailMetrics({ websiteId, auditId, pageId, version }: Ctx) {
  const req = useRequest(`pmetrics|${websiteId}|${pageId}|${auditId ?? ''}|${version}`, (signal) => getPerformancePageMetrics(websiteId, pageId, auditId, signal), true);
  if (req.loading && !req.data) return <PerfSkeleton label="Loading metrics" />;
  if (req.error) return <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>;
  if (!req.data) return null;
  if (req.data.length === 0) return <PerfEmpty title="No metrics returned">The provider returned no metrics for this page.</PerfEmpty>;
  // Every expected metric gets a row, so one the provider did not return is shown as Unavailable rather than silently missing.
  // A metric measured on several devices / Lab and Field gets one row each, so none is hidden behind another.
  const rows: PerfMetric[] = ALL_METRICS.flatMap((name) => {
    const found = req.data!.filter((m) => m.name === name);
    return found.length > 0 ? found : [{ name, value: null, unit: null, rating: null, source: null, device: null, measurementType: null, measuredAt: null, unavailableReason: null }];
  });
  return (
    <div className="so-table-scroll">
      <table className="so-table" aria-label="Page metrics">
        <thead><tr><th scope="col">Metric</th><th scope="col">Value</th><th scope="col">Unit</th><th scope="col">Rating</th><th scope="col">Source</th><th scope="col">Device</th><th scope="col">Lab / Field</th><th scope="col">Timestamp</th></tr></thead>
        <tbody>
          {rows.map((m, i) => (
            <tr key={`${m.name}-${m.device}-${m.measurementType}-${i}`}>
              <th scope="row">{perfLabel(m.name)}</th>
              <td>{isUnavailable(m) ? <span className="so-pp__na">Unavailable</span> : valueOnly(m)}{isUnavailable(m) && <div className="so-small so-text-muted">{unavailableText(m)}</div>}</td>
              <td>{m.unit ?? '—'}</td>
              <td>{isUnavailable(m) ? '—' : <RatingChip rating={m.rating} />}</td>
              <td>{m.source ?? '—'}</td>
              <td>{m.device ?? '—'}</td>
              <td><MeasurementBadge type={m.measurementType} /></td>
              <td>{formatDateTime(m.measuredAt)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

export function DetailIssues({ websiteId, auditId, pageId, version }: Ctx) {
  const req = useRequest(`pissues|${websiteId}|${pageId}|${auditId ?? ''}|${version}`, (signal) => listPerformancePageIssues(websiteId, pageId, auditId, signal), true);
  const [open, setOpen] = useState<PerfIssue | null>(null);
  if (req.loading && !req.data) return <PerfSkeleton label="Loading issues" />;
  if (req.error) return <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>;
  if (!req.data) return null;
  if (req.data.length === 0) return <PerfEmpty title="No performance issues">No performance problems were identified for this page.</PerfEmpty>;
  return (
    <>
      <div className="so-table-scroll">
        <table className="so-table" aria-label="Page performance issues">
          <thead><tr><th scope="col">Issue</th><th scope="col">Related Metric</th><th scope="col">Priority</th><th scope="col">Evidence</th><th scope="col">Recommendation</th><th scope="col">Status</th><th scope="col">Actions</th></tr></thead>
          <tbody>
            {req.data.map((i) => (
              <tr key={i.id}>
                <td>{i.title}</td>
                <td>{perfLabel(i.relatedMetric)}</td>
                <td><PriorityChip value={i.priority} /></td>
                <td>{i.evidence ?? <span className="so-pp__na">Unavailable</span>}</td>
                <td>{i.recommendation ?? <span className="so-pp__na">Unavailable</span>}</td>
                <td>{perfLabel(i.status)}</td>
                <td><Button type="button" onClick={() => setOpen(i)} aria-label={`View details for ${i.title}`}>View Details</Button></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {open && (
        <Dialog title={open.title} onClose={() => setOpen(null)}>
          <dl className="so-rec__facts">
            <div className="so-rec__fact"><dt>Related metric</dt><dd>{perfLabel(open.relatedMetric)}</dd></div>
            <div className="so-rec__fact"><dt>Priority</dt><dd><PriorityChip value={open.priority} /></dd></div>
            <div className="so-rec__fact"><dt>Status</dt><dd>{perfLabel(open.status)}</dd></div>
          </dl>
          <h4 className="so-pp__subtitle">Supporting provider evidence</h4>
          <pre className="so-pp__code"><code>{open.providerEvidence ?? 'Unavailable: the provider did not return evidence for this issue.'}</code></pre>
          <div className="so-rec__btnrow"><Button type="button" onClick={() => setOpen(null)}>Close</Button></div>
        </Dialog>
      )}
    </>
  );
}

export function DetailHistory({ websiteId, auditId, pageId, version }: Ctx) {
  const req = useRequest(`phistory|${websiteId}|${pageId}|${version}`, (signal) => getPerformancePageHistory(websiteId, pageId, signal), true);
  if (req.loading && !req.data) return <PerfSkeleton label="Loading history" />;
  if (req.error) return <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>;
  if (!req.data) return null;
  if (req.data.length === 0) return <PerfEmpty title="No historical audits">This page has not been audited before.</PerfEmpty>;
  return (
    <div className="so-table-scroll">
      <table className="so-table" aria-label="Page audit history">
        <thead><tr><th scope="col">Audit Date</th><th scope="col">Performance Score</th><th scope="col">LCP</th><th scope="col">INP</th><th scope="col">CLS</th><th scope="col">Device</th><th scope="col">Source</th><th scope="col">Measurement Type</th><th scope="col">Audit Status</th><th scope="col">Actions</th></tr></thead>
        <tbody>
          {req.data.map((h) => (
            <tr key={h.auditId} aria-current={h.auditId === auditId ? 'true' : undefined}>
              <td>{formatDateTime(h.auditedAt)}</td>
              <td><MetricCell metric={h.score} /></td>
              <td><MetricCell metric={h.lcp} /></td>
              <td><MetricCell metric={h.inp} /></td>
              <td><MetricCell metric={h.cls} /></td>
              <td>{h.device ?? '—'}</td>
              <td>{h.source ?? '—'}</td>
              <td><MeasurementBadge type={h.measurementType} /></td>
              <td>{h.status}</td>
              <td><Link to={performanceDetailPath(pageId, websiteId, h.auditId)} className="btn so-btn" aria-label={`Open audit from ${formatDateTime(h.auditedAt)}`}>Open</Link></td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

/** Shown under the header: the page's device, source and Lab/Field in one line. */
export const detailContext = (d: PerfPageDetail): string => contextText({ device: d.device, measurementType: d.measurementType, source: d.source });
