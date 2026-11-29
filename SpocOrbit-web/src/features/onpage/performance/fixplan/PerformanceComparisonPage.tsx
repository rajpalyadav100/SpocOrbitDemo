import { useRef, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Alert } from '../../../../components/Alert';
import { Button } from '../../../../components/Button';
import { Card } from '../../../../components/Card';
import { getPerformancePage } from '../../../../api/performanceApi';
import { createPageComparison, listPageComparisons } from '../../../../api/performanceFixApi';
import { newIdempotencyKey } from '../../../../api/verificationApi';
import type { ComparisonRow, ComparisonSide, PerfComparison } from '../../../../types/performanceFix';
import { ONPAGE_PATH, formatDateTimeLong, pagePath, withWebsite } from '../../lib';
import { FilterSelect } from '../../pageFacts/Controls';
import { useRequest } from '../../pageFacts/hooks';
import { MeasurementBadge, PerfEmpty, PerfSkeleton } from '../PerfBits';
import { PerfTrendChart } from '../PerfTrendChart';
import { performanceDetailPath, performancePath } from '../lib';
import { usePerfAction } from '../usePerfAction';
import { BackLink, ResultChip } from './FixPlanBits';
import { FixPlanShell, type FixPlanContext } from './FixPlanShell';
import { METRIC_LABEL, compareRow, fixPlanPath, improvementHistoryPath, incompatibleReason, valueText } from './lib';

// FE-ON-012-F2.8: before/after for ONE page. A comparison is shown only when page, device, measurement type and (where named) provider match;
// Lab is never compared with Field. Differences, results and percentages are calculated from the two audits' values and are hidden when a side is missing.
// The baseline is read-only here.

const ROW_ORDER: ReadonlyArray<ComparisonRow['metric']> = ['Score', 'LCP', 'INP', 'CLS', 'FCP', 'TTFB', 'SpeedIndex', 'TBT'];

export function PerformanceComparisonPage() {
  const { pageId = '' } = useParams();
  return (
    <FixPlanShell
      title="Performance Comparison"
      description="Before and after: compare a re-audit with the baseline under the same measurement conditions."
      crumbs={(websiteId, auditId) => [
        { label: 'Monitoring' },
        { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
        { label: 'Page Performance', to: websiteId ? performancePath(websiteId, auditId) : undefined },
        { label: 'Comparison' },
      ]}
    >
      {(ctx) => <Body pageId={pageId} {...ctx} />}
    </FixPlanShell>
  );
}

const sideLine = (s: ComparisonSide) => (
  <>{formatDateTimeLong(s.at)} · {s.device ?? 'Device unavailable'} · {s.source ?? 'Source unavailable'} · <MeasurementBadge type={s.measurementType} /></>
);

/** Two bars on a fixed 0-100 scale. The values are also written as text, so the chart is never the only source. */
function ScoreBars({ before, after }: { before: number | null; after: number | null }) {
  if (before === null || after === null) return <PerfEmpty title="Score unavailable">One of the two audits has no performance score.</PerfEmpty>;
  const W = 320, H = 150, base = 120;
  const bar = (v: number) => Math.max(0, Math.min(100, v)); // 0-100 maps to 0-100 user units
  return (
    <figure className="so-pp__chart">
      <figcaption className="visually-hidden">Before and after performance score</figcaption>
      <svg viewBox={`0 0 ${W} ${H}`} className="so-crawl__svg" role="img" aria-label={`Performance score before ${before}, after ${after}, out of 100.`}>
        <line x1={20} x2={W - 20} y1={base} y2={base} className="so-crawl__grid" />
        <rect x={70} width={70} y={base - bar(before)} height={bar(before)} className="so-fp__bar so-fp__bar--before" />
        <rect x={190} width={70} y={base - bar(after)} height={bar(after)} className="so-fp__bar so-fp__bar--after" />
        <text x={105} y={base - bar(before) - 4} textAnchor="middle" className="so-crawl__tick">{before}</text>
        <text x={225} y={base - bar(after) - 4} textAnchor="middle" className="so-crawl__tick">{after}</text>
        <text x={105} y={base + 16} textAnchor="middle" className="so-crawl__tick">Before</text>
        <text x={225} y={base + 16} textAnchor="middle" className="so-crawl__tick">After</text>
      </svg>
    </figure>
  );
}

function Summary({ c }: { c: PerfComparison }) {
  const by = (m: ComparisonRow['metric']) => c.rows.find((r) => r.metric === m);
  const score = by('Score');
  const card = (label: string, row: ComparisonRow | undefined) => {
    const o = row ? compareRow(row) : null;
    return (
      <div className="so-pp__metric" role="group" aria-label={label} key={label}>
        <div className="so-pp__metric-label">{label}</div>
        <div className={`so-pp__metric-value${!o || o.difference === null ? ' so-pp__metric-value--na' : ''}`}>{o ? o.differenceText : 'Unavailable'}</div>
        {o?.percentText && <div className="so-small so-text-muted">{o.percentText}</div>}
        <ResultChip result={o?.result ?? null} />
      </div>
    );
  };
  return (
    <div className="so-pp__metrics so-fp__summary">
      <div className="so-pp__metric" role="group" aria-label="Baseline Performance Score"><div className="so-pp__metric-label">Baseline Performance Score</div><div className="so-pp__metric-value">{valueText(score?.before ?? null, null)}</div></div>
      <div className="so-pp__metric" role="group" aria-label="Updated Performance Score"><div className="so-pp__metric-label">Updated Performance Score</div><div className="so-pp__metric-value">{valueText(score?.after ?? null, null)}</div></div>
      {card('Score difference', score)}
      {card('LCP difference', by('LCP'))}
      {card('INP difference', by('INP'))}
      {card('CLS difference', by('CLS'))}
    </div>
  );
}

function Body({ pageId, websiteId, auditId, canWrite, params, update }: { pageId: string } & FixPlanContext) {
  const baselineAuditId = params.get('baselineAuditId') ?? undefined;
  const planId = params.get('planId') ?? undefined;
  const comparisonId = params.get('comparisonId') ?? undefined;
  const [version, setVersion] = useState(0);
  const page = useRequest(`fpcmppage|${websiteId}|${pageId}|${auditId ?? ''}`, (signal) => getPerformancePage(websiteId, pageId, auditId, signal), true);
  const req = useRequest(`fpcmp|${websiteId}|${pageId}|${baselineAuditId ?? ''}|${planId ?? ''}|${version}`, (signal) => listPageComparisons(websiteId, pageId, { baselineAuditId, planId }, signal), true);
  const key = useRef(newIdempotencyKey());
  const create = usePerfAction(() => setVersion((v) => v + 1));
  const set = req.data;
  const items = set?.items ?? [];
  const c = items.find((i) => i.id === comparisonId) ?? items[0];
  const reason = c ? incompatibleReason(c, pageId) : null;
  const url = c?.pageUrl ?? page.data?.url;

  const compare = () => create.run(async () => { await createPageComparison(websiteId, pageId, { baselineAuditId, planId }, key.current); key.current = newIdempotencyKey(); }, 'Comparison created.');

  return (
    <>
      <div className="so-onpage__toolbar">
        <BackLink to={planId ? fixPlanPath(planId, websiteId, auditId) : performanceDetailPath(pageId, websiteId, auditId)}>{planId ? 'Back to Fix Plan' : 'Back to Page'}</BackLink>
        <Link to={improvementHistoryPath(pageId, websiteId, auditId)} className="btn so-btn so-onpage__btn">Improvement History</Link>
        {canWrite && set?.canCreate && <Button type="button" variant="primary" className="so-onpage__btn so-onpage__btn--primary" disabled={create.busy} onClick={() => void compare()}>{create.busy ? 'Comparing…' : 'Compare latest re-audit'}</Button>}
      </div>
      {create.error && <Alert variant="error">{create.error}</Alert>}
      {req.error && <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>}
      {req.loading && !set && <PerfSkeleton label="Loading comparison" />}
      {set && set.items.length === 0 && (
        <Card><PerfEmpty title="No re-audit results">Run a re-audit for this page, then compare it with the baseline. {url && <>Page: {pagePath(url)}.</>}</PerfEmpty></Card>
      )}

      {c && (
        <>
          <Card>
            <h3 className="so-card__title" title={c.pageUrl}>{pagePath(c.pageUrl)}</h3>
            {items.length > 1 && (
              <FilterSelect label="Comparison" value={c.id} options={items.map((i) => ({ value: i.id, label: [formatDateTimeLong(i.current.at), i.current.device, i.current.measurementType].filter(Boolean).join(' · ') }))} onChange={(v) => update({ comparisonId: v })} />
            )}
            <dl className="so-rec__facts">
              <div className="so-rec__fact"><dt>Baseline audit</dt><dd>{sideLine(c.baseline)}</dd></div>
              <div className="so-rec__fact"><dt>Re-audit</dt><dd>{sideLine(c.current)}</dd></div>
            </dl>
          </Card>

          {reason ? (
            <Alert variant="info">
              <strong>These measurements cannot be compared.</strong> {reason} Before/after values are shown as unavailable.
            </Alert>
          ) : (
            <>
              <Summary c={c} />
              <Card>
                <h3 className="so-card__title">Metric comparison</h3>
                <div className="so-table-scroll">
                  <table className="so-table so-a11y-table" aria-label="Before and after metric comparison">
                    <thead><tr><th scope="col">Metric</th><th scope="col">Before</th><th scope="col">After</th><th scope="col">Difference</th><th scope="col">Result</th></tr></thead>
                    <tbody>
                      {ROW_ORDER.map((m) => {
                        const row = c.rows.find((r) => r.metric === m) ?? { metric: m, unit: null, before: null, after: null };
                        const o = compareRow(row);
                        return (
                          <tr key={m}>
                            <th scope="row" data-label="Metric">{METRIC_LABEL[m]}</th>
                            <td data-label="Before">{valueText(row.before, row.unit)}</td>
                            <td data-label="After">{valueText(row.after, row.unit)}</td>
                            <td data-label="Difference">{o.differenceText}{o.percentText && <span className="so-text-muted"> ({o.percentText})</span>}</td>
                            <td data-label="Result"><ResultChip result={o.result} /></td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
              </Card>
              <div className="so-pp__two">
                <Card><h3 className="so-card__title">Before / After Performance Score</h3><ScoreBars before={c.rows.find((r) => r.metric === 'Score')?.before ?? null} after={c.rows.find((r) => r.metric === 'Score')?.after ?? null} /></Card>
                <Card><h3 className="so-card__title">Performance improvement timeline</h3><PerfTrendChart title="Performance score timeline" series={c.trends.Score} description="Performance score over time for this page" /></Card>
                <Card><h3 className="so-card__title">LCP trend</h3><PerfTrendChart title="LCP trend" series={c.trends.LCP} /></Card>
                <Card><h3 className="so-card__title">INP trend</h3><PerfTrendChart title="INP trend" series={c.trends.INP} /></Card>
                <Card><h3 className="so-card__title">CLS trend</h3><PerfTrendChart title="CLS trend" series={c.trends.CLS} /></Card>
              </div>
            </>
          )}
        </>
      )}
    </>
  );
}
