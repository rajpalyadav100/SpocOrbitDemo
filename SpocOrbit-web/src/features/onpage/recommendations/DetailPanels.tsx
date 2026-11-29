import { useState } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { PaidFeatureNotice } from '../../../components/PaidFeatureNotice';
import { showToast } from '../../../components/Toast';
import { newIdempotencyKey } from '../../../api/verificationApi';
import { explainAiSuggestion, generateAiSuggestion, updateRecommendation } from '../../../api/recommendationsApi';
import type { RecDetail } from '../../../types/recommendations';
import { PAID_FEATURE, usePlanFeature } from '../../billing/usePlanFeature';
import { copyText } from '../../fixes/lib/code';
import { formatDateTime } from '../lib';
import { Chip } from '../metadata/MdTable';
import { aiTypeOf, can, inputFromDetail, recLabel } from './lib';
import { useRecAction } from './useRecAction';

// FE-ON-011.3: the Details and AI Suggestions tabs of the detail page. AI text is shown as text only, labelled a suggestion, and is never saved as approved.

const dash = <span className="so-text-muted" aria-label="Not available">—</span>;

export function DetailsPanel({ d }: { d: RecDetail }) {
  return (
    <>
      <dl className="so-rec__facts">
        <dt>Page URL</dt><dd>{d.pageUrl}</dd>
        <dt>Type</dt><dd>{recLabel(d.type)}</dd>
        <dt>Priority</dt><dd><Chip value={d.priority} /></dd>
        <dt>Status</dt><dd><Chip value={d.status} label={recLabel(d.status)} /></dd>
        <dt>Source</dt><dd>{recLabel(d.source)}</dd>
        <dt>Created</dt><dd>{formatDateTime(d.createdAt)}</dd>
        <dt>Updated</dt><dd>{formatDateTime(d.updatedAt)}</dd>
        <dt>Current page title</dt><dd>{d.currentTitle ?? dash}</dd>
        <dt>Current meta description</dt><dd>{d.currentMetaDescription ?? dash}</dd>
      </dl>
      <h4 className="so-card__title">Recommendation</h4>
      <p className="so-rec__text">{d.description || d.title}</p>
      <h4 className="so-card__title">Suggested action</h4>
      <p className="so-rec__text">{d.suggestedAction ?? 'No suggested action was returned.'}</p>
      {d.expectedImpact && (
        <>
          <h4 className="so-card__title">Expected impact</h4>
          <p className="so-rec__text">{d.expectedImpact}</p>
        </>
      )}
      <p className="so-text-muted so-small mb-0">Approving a recommendation does not change your live website.</p>
    </>
  );
}

export function AiSuggestionPanel({ websiteId, d, onSaved }: { websiteId: string; d: RecDetail; onSaved: () => void }) {
  const s = d.aiSuggestion;
  const [title, setTitle] = useState(s?.title ?? '');
  const [meta, setMeta] = useState(s?.metaDescription ?? '');
  const [content, setContent] = useState(s?.content ?? '');
  const [generatedAt, setGeneratedAt] = useState(s?.generatedAt ?? null);
  const [explanation, setExplanation] = useState(s?.explanation ?? null);
  const [comparing, setComparing] = useState(false);
  const gen = useRecAction();
  const save = useRecAction(onSaved);
  const explain = useRecAction();

  const canEdit = can(d, 'edit');
  const aiType = aiTypeOf(d.type);
  // PLAN-FREE-001: generating and explaining call a paid AI provider; a saved suggestion can still be read, edited and copied.
  const aiLocked = usePlanFeature(PAID_FEATURE.ai).locked;
  const hasText = !!(title || meta || content);

  const regenerate = () => {
    if (!aiType) return;
    void gen.run(async () => {
      const r = await generateAiSuggestion(
        websiteId,
        { type: aiType, auditId: d.auditId ?? undefined, pageUrl: d.pageUrl, keywords: d.tags, context: '', tone: 'Professional', length: 'Standard', includePageFacts: true },
        newIdempotencyKey(),
      );
      // The new text only fills the editor; nothing is saved until the user presses Save suggestion.
      setTitle(r.title ?? '');
      setMeta(r.metaDescription ?? '');
      setContent(r.content);
      setExplanation(r.explanation);
      setGeneratedAt(r.generatedAt);
    }, 'New suggestion generated. Review and edit it before saving.');
  };

  const copy = async () => showToast((await copyText([title, meta, content].filter(Boolean).join('\n\n'))) === 'copied' ? 'Content copied.' : 'Copy is not available in this browser');

  return (
    <>
      <Alert variant="info">AI-generated content is a suggestion. Review and edit it before using it; it is never applied to your website automatically.</Alert>
      {gen.error && <Alert variant="error">{gen.error}</Alert>}
      {save.error && <Alert variant="error">{save.error}</Alert>}
      {explain.error && <Alert variant="error">{explain.error}</Alert>}
      {aiLocked && <PaidFeatureNotice compact title="AI suggestions" />}

      {!hasText && !gen.busy && (
        <div className="so-empty">
          <div className="so-empty__title">No AI suggestion yet</div>
          {canEdit && aiType && !aiLocked && <Button type="button" variant="primary" onClick={regenerate} disabled={gen.busy}>Generate suggestion</Button>}
        </div>
      )}

      {hasText && (
        <>
          <p className="so-text-muted so-small">Source: {s?.source ?? 'AI'} · Generated: {generatedAt ? formatDateTime(generatedAt) : 'Unavailable'}</p>
          <label className="so-field-inline so-rec__block"><span>Title (suggestion)</span>
            <input type="text" value={title} onChange={(e) => setTitle(e.target.value)} disabled={!canEdit || save.busy} />
          </label>
          <label className="so-field-inline so-rec__block"><span>Meta description (suggestion)</span>
            <textarea rows={3} value={meta} onChange={(e) => setMeta(e.target.value)} disabled={!canEdit || save.busy} />
          </label>
          <label className="so-field-inline so-rec__block"><span>Content (suggestion)</span>
            <textarea rows={6} value={content} onChange={(e) => setContent(e.target.value)} disabled={!canEdit || save.busy} />
          </label>
          {comparing && (
            <div className="so-rec__compare-grid" role="region" aria-label="Compare with current content">
              <div><h4 className="so-card__title">Current</h4><p className="so-rec__text"><strong>{d.currentTitle ?? 'Unavailable'}</strong></p><p className="so-rec__text">{d.currentMetaDescription ?? 'Unavailable'}</p></div>
              <div><h4 className="so-card__title">Suggested</h4><p className="so-rec__text"><strong>{title || '—'}</strong></p><p className="so-rec__text">{meta || '—'}</p></div>
            </div>
          )}
        </>
      )}

      {s && s.additionalIdeas.length > 0 && (
        <>
          <h4 className="so-card__title">Additional ideas</h4>
          <ul>{s.additionalIdeas.map((i) => <li key={`${i.type}-${i.label}`}><strong>{recLabel(i.type)}:</strong> {i.label}</li>)}</ul>
        </>
      )}
      {explanation && <><h4 className="so-card__title">Explanation</h4><p className="so-rec__text">{explanation}</p></>}
      {s && s.evidenceRefs.length > 0 && <p className="so-text-muted so-small">Supporting evidence: {s.evidenceRefs.join(', ')}</p>}

      <div className="so-rec__btnrow">
        {canEdit && !aiLocked && <Button type="button" onClick={regenerate} disabled={!aiType || gen.busy} title={aiType ? undefined : 'Regenerate is not available for this type'}>{gen.busy ? 'Generating…' : 'Regenerate'}</Button>}
        {hasText && <Button type="button" onClick={() => void copy()}>Copy content</Button>}
        {hasText && <Button type="button" onClick={() => setComparing((c) => !c)} aria-pressed={comparing}>Compare with current</Button>}
        {s && !aiLocked && <Button type="button" onClick={() => void explain.run(async () => setExplanation(await explainAiSuggestion(websiteId, d.id)), 'Explanation ready.')} disabled={explain.busy}>{explain.busy ? 'Explaining…' : 'Explain'}</Button>}
        {canEdit && hasText && (
          <Button type="button" variant="primary" disabled={save.busy}
            onClick={() => void save.run(() => updateRecommendation(websiteId, d.id, inputFromDetail(d, { title: title || null, metaDescription: meta || null, content: content || null })), 'Suggestion saved.')}>
            {save.busy ? 'Saving…' : 'Save suggestion'}
          </Button>
        )}
      </div>
    </>
  );
}
