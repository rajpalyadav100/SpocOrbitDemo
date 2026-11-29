import { useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Dialog } from '../../../components/Dialog';
import { PaidFeatureNotice } from '../../../components/PaidFeatureNotice';
import { showToast } from '../../../components/Toast';
import { newIdempotencyKey } from '../../../api/verificationApi';
import { explainPerformanceRecommendation, generatePerformanceRecommendations, listPerformanceRecommendations } from '../../../api/performanceApi';
import type { PerfAiGuidance, PerfRecommendation } from '../../../types/performance';
import { PAID_FEATURE, usePlanFeature } from '../../billing/usePlanFeature';
import { copyText } from '../../fixes/lib/code';
import { formatDateTimeLong, pagePath } from '../lib';
import { FactsPagination } from '../pageFacts/Controls';
import { safeHttpUrl } from '../pageFacts/lib';
import { useRequest } from '../pageFacts/hooks';
import { RecTabs } from '../recommendations/RecTabs';
import { PerfEmpty, PerfSkeleton, PriorityChip } from './PerfBits';
import { PERF_REC_TABS, gainText, perfLabel, perfPageNumber, perfRecFiltersFromUrl, performanceDetailPath, type PerfTabProps } from './lib';
import { usePerfAction } from './usePerfAction';

// FE-ON-012-F1.5 / F1.4 tab 4: recommendations (whole audit, or one page when `pageId` is set). Categories, paging and the open recommendation live
// in the URL. AI guidance is a suggestion only: nothing here changes the website.
// DG-ON-012-F2.1: with `selection` the table gains a "Select for Fix Plan" column (used by the page-wise recommendations screen).

interface Props extends PerfTabProps {
  /** Set on the page detail screen: only that page's recommendations. */
  pageId?: string;
  /** F2: selected recommendation ids and the toggle. The owner decides what a selection may contain. */
  selection?: { ids: ReadonlySet<string>; onToggle: (rec: PerfRecommendation) => void };
}

function copyBody(r: PerfRecommendation): string {
  return [r.title, r.description, r.implementationGuidance ? `Implementation: ${r.implementationGuidance}` : '', `Page: ${r.pageUrl}`, `Metric: ${r.metric}`]
    .filter(Boolean).join('\n\n');
}

function Guidance({ g }: { g: PerfAiGuidance }) {
  return (
    <section className="so-pp__ai" aria-label="AI guidance">
      <p className="so-pp__ai-label"><strong>AI-generated suggestion.</strong> Review it before use. SpocOrbit does not change your website or code.</p>
      <h4 className="so-pp__subtitle">Explanation</h4>
      <p className="so-rec__text">{g.explanation}</p>
      {g.steps.length > 0 && (<><h4 className="so-pp__subtitle">Implementation steps</h4><ol>{g.steps.map((s, i) => <li key={i}>{s}</li>)}</ol></>)}
      {g.codeExamples.map((c, i) => (
        <div key={i}><div className="so-small so-text-muted">Example ({c.language})</div><pre className="so-pp__code"><code>{c.code}</code></pre></div>
      ))}
      {g.expectedImpact && (<><h4 className="so-pp__subtitle">Expected performance impact</h4><p>{g.expectedImpact}</p></>)}
      {g.resources.length > 0 && (
        <>
          <h4 className="so-pp__subtitle">Related resources</h4>
          <ul>{g.resources.map((r, i) => { const href = safeHttpUrl(r.url); return <li key={i}>{href ? <a href={href} target="_blank" rel="noopener noreferrer">{r.title}</a> : r.title}</li>; })}</ul>
        </>
      )}
      {g.generatedAt && <p className="so-small so-text-muted">Generated {formatDateTimeLong(g.generatedAt)}</p>}
    </section>
  );
}

function Details({ websiteId, auditId, rec, canWrite, onClose }: { websiteId: string; auditId?: string; rec: PerfRecommendation; canWrite: boolean; onClose: () => void }) {
  const key = useRef(newIdempotencyKey());
  const [guidance, setGuidance] = useState<PerfAiGuidance | null>(null);
  const ai = usePerfAction();
  // PLAN-FREE-001: AI guidance calls a paid AI provider.
  const aiLocked = usePlanFeature(PAID_FEATURE.ai).locked;
  const generate = () => ai.run(async () => { setGuidance(await explainPerformanceRecommendation(websiteId, rec.id, key.current)); key.current = newIdempotencyKey(); }, 'AI guidance generated.');
  const copy = async () => showToast((await copyText(copyBody(rec))) === 'copied' ? 'Recommendation copied.' : 'Copy is not available in this browser.');

  return (
    <Dialog title={rec.title} onClose={onClose}>
      <div className="so-pp__detail">
        <p className="so-rec__text">{rec.description}</p>
        {rec.why && (<><h4 className="so-pp__subtitle">Why this affects performance</h4><p className="so-rec__text">{rec.why}</p></>)}
        <dl className="so-rec__facts">
          <div className="so-rec__fact"><dt>Affected page</dt><dd><Link to={performanceDetailPath(rec.pageId, websiteId, auditId)}>{pagePath(rec.pageUrl)}</Link></dd></div>
          <div className="so-rec__fact"><dt>Related metric</dt><dd>{rec.metric}</dd></div>
          <div className="so-rec__fact"><dt>Priority</dt><dd><PriorityChip value={rec.priority} /></dd></div>
          <div className="so-rec__fact"><dt>Impact</dt><dd>{rec.impact}</dd></div>
          <div className="so-rec__fact"><dt>Effort</dt><dd>{rec.effort}</dd></div>
          <div className="so-rec__fact"><dt>Expected gain</dt><dd>{gainText(rec.expectedGainMin, rec.expectedGainMax)}</dd></div>
          <div className="so-rec__fact"><dt>Source</dt><dd>{rec.source === 'AI' ? 'AI-generated' : 'Rule-based'} · {formatDateTimeLong(rec.createdAt)}</dd></div>
          <div className="so-rec__fact"><dt>Status</dt><dd>{perfLabel(rec.status)}</dd></div>
        </dl>
        <h4 className="so-pp__subtitle">Supporting evidence</h4>
        <p className="so-rec__text">{rec.evidence ?? <span className="so-pp__na">Unavailable</span>}</p>
        <h4 className="so-pp__subtitle">Implementation guidance</h4>
        <p className="so-rec__text">{rec.implementationGuidance ?? <span className="so-pp__na">Unavailable</span>}</p>

        {ai.error && <Alert variant="error">{ai.error}</Alert>}
        <div aria-live="polite">{ai.busy && <p className="so-text-muted">Generating AI guidance…</p>}</div>
        {guidance && <Guidance g={guidance} />}
        {canWrite && aiLocked && <PaidFeatureNotice compact title="AI guidance" />}
      </div>
      <div className="so-rec__btnrow">
        {canWrite && !aiLocked && <Button type="button" variant="primary" disabled={ai.busy} onClick={() => void generate()}>{ai.busy ? 'Generating…' : guidance ? 'Regenerate with AI' : 'Generate with AI'}</Button>}
        <Button type="button" onClick={() => void copy()}>Copy Recommendation</Button>
        <Button type="button" onClick={onClose}>Close</Button>
      </div>
    </Dialog>
  );
}

export function RecommendationsPanel({ websiteId, auditId, pageId, params, update, version, canWrite, selection }: Props) {
  const filters = perfRecFiltersFromUrl(params, auditId, pageId);
  const page = perfPageNumber(params);
  const [reloadKey, setReloadKey] = useState(0);
  const req = useRequest(`recs|${websiteId}|${params.toString()}|${pageId ?? ''}|${version}|${reloadKey}`, (signal) =>
    listPerformanceRecommendations(websiteId, { ...filters, pageNumber: page, pageSize: 10 }, signal), true);
  const [openId, setOpenId] = useState<string | null>(null);
  const genKey = useRef(newIdempotencyKey());
  const gen = usePerfAction(() => setReloadKey((k) => k + 1));

  const d = req.data;
  const active = (filters.metric ?? 'All') as (typeof PERF_REC_TABS)[number]['key'];
  const tabs = PERF_REC_TABS.map((t) => ({ key: t.key, label: d && d.counts[t.key] !== undefined ? `${t.label} (${d.counts[t.key]})` : t.label }));
  const open = d?.items.find((r) => r.id === openId);
  const generate = () => gen.run(async () => { await generatePerformanceRecommendations(websiteId, auditId!, genKey.current); genKey.current = newIdempotencyKey(); }, 'Recommendations generated.');
  const copyRow = async (r: PerfRecommendation) => showToast((await copyText(copyBody(r))) === 'copied' ? 'Recommendation copied.' : 'Copy is not available in this browser.');

  return (
    <Card>
      {!pageId && canWrite && auditId && (
        <div className="so-pp__aibar">
          <div><strong>AI Improvement Plan</strong><div className="so-small so-text-muted">Rule-based recommendations are created from the selected audit. Your website is not changed.</div></div>
          <Button type="button" variant="primary" disabled={gen.busy} onClick={() => void generate()}>{gen.busy ? 'Generating…' : 'Generate Recommendations'}</Button>
        </div>
      )}
      {gen.error && <Alert variant="error">{gen.error}</Alert>}
      {req.error && <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>}

      <RecTabs label="Recommendation categories" idPrefix="perfrec" tabs={tabs} active={active} onSelect={(k) => update({ metric: k === 'All' ? undefined : k, page: undefined })}>
        {req.loading && !d && <PerfSkeleton label="Loading recommendations" />}
        {d && d.items.length === 0 && <PerfEmpty title="No recommendations">No recommendations exist for this selection yet. Generate recommendations after an audit completes.</PerfEmpty>}
        {d && d.items.length > 0 && (
          <>
            <div className="so-table-scroll">
              <table className="so-table" aria-label="Performance improvement recommendations">
                <thead><tr>{selection && <th scope="col">Select for Fix Plan</th>}<th scope="col">Recommendation</th>{!pageId && <th scope="col">Affected Page</th>}<th scope="col">Metric</th><th scope="col">Impact</th><th scope="col">Effort</th><th scope="col">Expected Gain</th><th scope="col">Status</th><th scope="col">Action</th></tr></thead>
                <tbody>
                  {d.items.map((r) => (
                    <tr key={r.id}>
                      {selection && (
                        <td>
                          <input type="checkbox" checked={selection.ids.has(r.id)} onChange={() => selection.onToggle(r)} aria-label={`Select for Fix Plan: ${r.title}`} />
                        </td>
                      )}
                      <td>{r.title}<div className="so-small so-text-muted">{r.source === 'AI' ? 'AI suggestion' : 'Rule-based'}</div></td>
                      {!pageId && <td><Link to={performanceDetailPath(r.pageId, websiteId, auditId)} title={r.pageUrl}>{pagePath(r.pageUrl)}</Link></td>}
                      <td>{r.metric}</td>
                      <td><PriorityChip value={r.impact} /></td>
                      <td>{r.effort}</td>
                      <td>{gainText(r.expectedGainMin, r.expectedGainMax)}</td>
                      <td>{perfLabel(r.status)}</td>
                      <td>
                        <Button type="button" onClick={() => setOpenId(r.id)} aria-label={`View recommendation ${r.title}`}>View</Button>{' '}
                        <Button type="button" onClick={() => void copyRow(r)} aria-label={`Copy recommendation ${r.title}`}>Copy</Button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <FactsPagination page={page} pageSize={d.pageSize} totalCount={d.totalCount} noun="recommendations" onPage={(n) => update({ page: n === 1 ? undefined : String(n) })} />
          </>
        )}
      </RecTabs>
      {open && <Details websiteId={websiteId} auditId={auditId} rec={open} canWrite={canWrite} onClose={() => setOpenId(null)} />}
    </Card>
  );
}
