import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Alert } from '../../../../components/Alert';
import { Button } from '../../../../components/Button';
import { Card } from '../../../../components/Card';
import { showToast } from '../../../../components/Toast';
import { getFixPlanItemGuide, updateFixPlanItemStatus } from '../../../../api/performanceFixApi';
import type { FixGuide, FixGuideExample } from '../../../../types/performanceFix';
import { copyText } from '../../../fixes/lib/code';
import { ONPAGE_PATH, pagePath, withWebsite } from '../../lib';
import { useRequest } from '../../pageFacts/hooks';
import { safeHttpUrl } from '../../pageFacts/lib';
import { RecTabs } from '../../recommendations/RecTabs';
import { TextAreaField } from '../../recommendations/formControls';
import { useUnsavedGuard } from '../../recommendations/useUnsavedGuard';
import { PerfEmpty, PerfSkeleton, PriorityChip } from '../PerfBits';
import { performanceDetailPath, performancePath } from '../lib';
import { usePerfAction } from '../usePerfAction';
import { BackLink, FixStatusChip } from './FixPlanBits';
import { FixPlanShell, type FixPlanContext } from './FixPlanShell';
import { GUIDE_TABS, fixErrorMessage, fixPlanPath, fixPlansPath, isGuideTab, tokenizeCode } from './lib';

// FE-ON-012-F2.5: technical guidance for ONE fix item. Everything here is read-only guidance: code is shown and can be copied, but it is never executed,
// sent anywhere or deployed. Unsaved implementation notes stay in this page's state while the user switches tabs.

export function ImplementationGuidePage() {
  const { planId = '', itemId = '' } = useParams();
  return (
    <FixPlanShell
      title="Implementation Guide"
      description="Technical guidance for this fix. SpocOrbit does not change your website or deploy code."
      crumbs={(websiteId, auditId) => [
        { label: 'Monitoring' },
        { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
        { label: 'Page Performance', to: websiteId ? performancePath(websiteId, auditId) : undefined },
        { label: 'Fix Plans', to: websiteId ? fixPlansPath(websiteId, auditId) : undefined },
        { label: 'Implementation Guide' },
      ]}
    >
      {(ctx) => <Body planId={planId} itemId={itemId} {...ctx} />}
    </FixPlanShell>
  );
}

function CodeBlock({ example }: { example: FixGuideExample }) {
  const copy = async () => showToast((await copyText(example.code)) === 'copied' ? 'Code copied.' : 'Copy is not available in this browser.');
  return (
    <div className="so-fp__code">
      <div className="so-fp__codehead">
        <span>{example.title ?? 'Example'} <span className="so-pp__type so-pp__type--field">{example.language}<span className="visually-hidden"> language</span></span></span>
        <Button type="button" onClick={() => void copy()} aria-label={`Copy code: ${example.title ?? example.language}`}>Copy Code</Button>
      </div>
      {example.fileContext && <p className="so-small so-text-muted mb-1">Where to apply: {example.fileContext}</p>}
      <div className="so-fp__codescroll" role="region" tabIndex={0} aria-label={`${example.title ?? example.language} code`}>
        <pre className="so-pp__code"><code>{tokenizeCode(example.code).map((t, i) => <span key={i} className={t.kind === 'plain' ? undefined : `so-fp__tok so-fp__tok--${t.kind}`}>{t.text}</span>)}</code></pre>
      </div>
    </div>
  );
}

function GuideTab({ g }: { g: FixGuide }) {
  return (
    <div className="so-pp__stack">
      <section><h4 className="so-pp__subtitle">What to do</h4><p className="so-rec__text">{g.whatToDo}</p></section>
      <section><h4 className="so-pp__subtitle">Why it matters</h4><p className="so-rec__text">{g.whyItMatters ?? <span className="so-pp__na">Unavailable</span>}</p></section>
      <section><h4 className="so-pp__subtitle">Step-by-step instructions</h4>{g.steps.length ? <ol>{g.steps.map((s, i) => <li key={i}>{s}</li>)}</ol> : <p className="so-pp__na">Unavailable</p>}</section>
      <section><h4 className="so-pp__subtitle">How to validate the fix</h4>{g.validation.length ? <ol>{g.validation.map((s, i) => <li key={i}>{s}</li>)}</ol> : <p className="so-pp__na">Unavailable</p>}</section>
    </div>
  );
}

function Body({ planId, itemId, websiteId, auditId, canWrite, params, update }: { planId: string; itemId: string } & FixPlanContext) {
  const [version, setVersion] = useState(0);
  const req = useRequest(`fpguide|${websiteId}|${planId}|${itemId}|${version}`, (signal) => getFixPlanItemGuide(websiteId, planId, itemId, signal), true);
  const g = req.data;
  const [draft, setDraft] = useState<string | null>(null);
  const notes = draft ?? g?.notes ?? '';
  const dirty = draft !== null && draft !== (g?.notes ?? '');
  const guard = useUnsavedGuard(dirty);
  const save = usePerfAction(() => { setDraft(null); setVersion((v) => v + 1); }, fixErrorMessage);
  const tabParam = params.get('tab');
  const tab = isGuideTab(tabParam) ? tabParam : 'guide';

  const writeNotes = () => save.run(() => updateFixPlanItemStatus(websiteId, planId, itemId, { status: g!.status, notes: notes.trim() || null }, g!.eTag), 'Implementation notes saved.');
  const complete = () => save.run(() => updateFixPlanItemStatus(websiteId, planId, itemId, { status: 'Completed', notes: notes.trim() || null }, g!.eTag), 'Marked as completed.');

  return (
    <>
      <div className="so-onpage__toolbar">
        <BackLink to={fixPlanPath(planId, websiteId, auditId)}>Back to Fix Plan</BackLink>
        <Link to={fixPlanPath(planId, websiteId, auditId, 'history')} className="btn so-btn so-onpage__btn">View History</Link>
      </div>

      {req.error && <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>}
      {req.loading && !g && <PerfSkeleton label="Loading implementation guide" />}

      {g && (
        <>
          <Card>
            <div className="so-pp__cardhead"><h3 className="so-card__title">{g.title}</h3><FixStatusChip status={g.status} /></div>
            <dl className="so-rec__facts">
              <div className="so-rec__fact"><dt>Affected page</dt><dd><Link to={performanceDetailPath(g.pageId, websiteId, auditId)} title={g.pageUrl}>{pagePath(g.pageUrl)}</Link></dd></div>
              <div className="so-rec__fact"><dt>Related metric</dt><dd>{g.metric}</dd></div>
              <div className="so-rec__fact"><dt>Priority</dt><dd><PriorityChip value={g.priority} /></dd></div>
              <div className="so-rec__fact"><dt>Effort</dt><dd>{g.effort}</dd></div>
              <div className="so-rec__fact"><dt>Expected impact</dt><dd>{g.expectedImpact ?? <span className="so-pp__na">Unavailable</span>}</dd></div>
            </dl>
            <p className="so-small so-text-muted mb-0">Guidance only. Apply changes in your own codebase; nothing here is executed or published automatically.</p>
          </Card>

          <RecTabs label="Implementation guide sections" idPrefix="fpguide" tabs={GUIDE_TABS} active={tab} onSelect={(t) => update({ tab: t === 'guide' ? undefined : t })}>
            {tab === 'guide' && <GuideTab g={g} />}
            {tab === 'code' && (g.codeExamples.length === 0 ? <PerfEmpty title="No code examples">No code example is available for this fix.</PerfEmpty> : g.codeExamples.map((c, i) => <CodeBlock key={i} example={c} />))}
            {tab === 'resources' && (g.resources.length === 0 ? <PerfEmpty title="No resources">No documentation links are available for this fix.</PerfEmpty> : (
              <ul className="so-pp__list">{g.resources.map((r, i) => { const href = safeHttpUrl(r.url); return <li key={i}>{href ? <a href={href} target="_blank" rel="noopener noreferrer">{r.title}<span className="visually-hidden"> (opens in a new tab)</span></a> : r.title}</li>; })}</ul>
            ))}
            {tab === 'before-after' && (g.beforeAfter.length === 0 ? <PerfEmpty title="No before/after example">No example is available for this fix.</PerfEmpty> : g.beforeAfter.map((x, i) => (
              <section key={i} className="so-fp__ba" aria-label={x.title}>
                <h4 className="so-pp__subtitle">{x.title}</h4>
                <p className="so-small mb-2"><strong>{x.kind === 'Illustrative' ? 'Illustrative example' : 'Measured on this page'}</strong>{x.kind === 'Illustrative' && ' — sample values, not a measurement of this page.'}</p>
                <dl className="so-fp__ba-grid"><div><dt>Before</dt><dd>{x.before}</dd></div><div><dt>After</dt><dd>{x.after}</dd></div></dl>
              </section>
            )))}
          </RecTabs>

          <Card>
            <h3 className="so-card__title">Implementation notes</h3>
            {save.error && <Alert variant="error">{save.error}</Alert>}
            <TextAreaField label="Notes" name="guideNotes" value={notes} rows={4} maxLength={2000} disabled={!g.canEdit || save.busy} onChange={setDraft} />
            {g.canEdit && canWrite && (
              <div className="so-rec__btnrow">
                <Button type="button" disabled={!dirty || save.busy} onClick={() => void writeNotes()}>{save.busy ? 'Saving…' : 'Save Notes'}</Button>
                <Button type="button" variant="primary" disabled={g.status === 'Completed' || save.busy} onClick={() => void complete()}>Mark as Completed</Button>
              </div>
            )}
          </Card>
        </>
      )}
      {guard.dialog}
    </>
  );
}
