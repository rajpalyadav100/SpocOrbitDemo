import { useState } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { ChipInput } from '../../../components/ChipInput';
import { Field } from '../../../components/Field';
import { PaidFeatureNotice } from '../../../components/PaidFeatureNotice';
import { newIdempotencyKey } from '../../../api/verificationApi';
import { generateAiSuggestion, getAiUsage } from '../../../api/recommendationsApi';
import type { AiGenerateResult, AiGenerationType, AiLength, AiTone, RecInput, RecPriority, RecSettings, RecSource, RecStatus, RecType } from '../../../types/recommendations';
import { PAID_FEATURE, usePlanFeature } from '../../billing/usePlanFeature';
import { useRequest } from '../pageFacts/hooks';
import { AiUsageSummary } from './AiUsageSummary';
import { CheckboxField, SelectField, TextAreaField } from './formControls';
import {
  AI_CONTEXT_MAX, AI_LENGTHS, AI_TONES, AI_TYPES, REC_NOTES_MAX, REC_PRIORITIES, REC_TITLE_MAX, REC_TYPES, opts, recErrorMessage, recLabel, type RecErrors,
} from './lib';

// FE-ON-011.4: the panels of the Create/Edit form that hold their own controls. The form state lives in the page, so values survive switching tabs.

export interface FormState {
  pageUrl: string;
  type: RecType;
  priority: RecPriority;
  title: string;
  notes: string;
  status: RecStatus;
  assigneeId: string;
  tags: string[];
  createFixTask: boolean;
  evidenceIds: string[];
  issueIds: string[];
  /** The suggestion the user chose to keep (already edited); null = none. */
  ai: { title: string; metaDescription: string; content: string } | null;
}

export interface AiDraft {
  type: AiGenerationType;
  keywords: string[];
  context: string;
  prompt: string;
  tone: AiTone;
  length: AiLength;
  includeFacts: boolean;
  result: AiGenerateResult | null;
  title: string;
  meta: string;
  content: string;
}

export const emptyAiDraft: AiDraft = {
  type: 'TitleMeta', keywords: [], context: '', prompt: '', tone: 'Professional', length: 'Standard', includeFacts: true, result: null, title: '', meta: '', content: '',
};

export function toInput(f: FormState, auditId?: string): RecInput {
  const ai = f.ai && (f.ai.title || f.ai.metaDescription || f.ai.content) ? { title: f.ai.title || null, metaDescription: f.ai.metaDescription || null, content: f.ai.content || null } : null;
  return {
    auditId, pageUrl: f.pageUrl.trim(), type: f.type, priority: f.priority, title: f.title.trim(), notes: f.notes, status: f.status, assigneeId: f.assigneeId || null,
    tags: f.tags, createFixTask: f.createFixTask, evidenceIds: f.evidenceIds, issueIds: f.issueIds, aiSuggestion: ai,
  };
}

// ---- Tab 1: Basic Information ----

interface BasicProps {
  form: FormState;
  errors: RecErrors;
  disabled: boolean;
  settings: RecSettings;
  statusOptions: RecStatus[];
  source: RecSource;
  assignees: Array<{ value: string; label: string }>;
  onChange: (patch: Partial<FormState>) => void;
}

export function BasicTab({ form, errors, disabled, settings, statusOptions, source, assignees, onChange }: BasicProps) {
  return (
    <>
      <Field label="Page URL" name="recPageUrl" type="url" value={form.pageUrl} placeholder="https://example.com/page" required error={errors.pageUrl} disabled={disabled} onChange={(e) => onChange({ pageUrl: e.target.value })} />
      <div className="so-rec__row2">
        <SelectField label="Recommendation type" name="recType" value={form.type} options={opts(REC_TYPES)} error={errors.type} disabled={disabled} onChange={(v) => onChange({ type: v as RecType })} />
        <SelectField label="Priority" name="recPriority" value={form.priority} options={REC_PRIORITIES.map((p) => ({ value: p, label: p }))} error={errors.priority} disabled={disabled} onChange={(v) => onChange({ priority: v as RecPriority })} />
      </div>
      <TextAreaField label="Recommendation" name="recTitle" value={form.title} maxLength={REC_TITLE_MAX} error={errors.title} disabled={disabled} onChange={(v) => onChange({ title: v })} />
      <TextAreaField label="Details / Notes (optional)" name="recNotes" value={form.notes} maxLength={REC_NOTES_MAX} error={errors.notes} disabled={disabled} onChange={(v) => onChange({ notes: v })} />
      <div className="so-rec__row2">
        <SelectField label="Status" name="recStatus" value={form.status} options={opts(statusOptions)} error={errors.status} disabled={disabled || statusOptions.length <= 1}
          hint="Only the changes the server allows are offered." onChange={(v) => onChange({ status: v as RecStatus })} />
        <div className="mb-3">
          <span className="so-label d-block">Source</span>
          <p className="mb-0" id="recSource">{recLabel(source)}</p>
          <div className="so-text-muted so-small">Set by the server when you save.</div>
        </div>
      </div>
      {settings.supportsAssignee && (
        <SelectField label="Assignee (optional)" name="recAssignee" value={form.assigneeId} blank="Unassigned" options={assignees} disabled={disabled} onChange={(v) => onChange({ assigneeId: v })} />
      )}
      <ChipInput label="Tags (optional)" name="recTags" values={form.tags} onChange={(tags) => onChange({ tags })} disabled={disabled} placeholder="Type a tag and press Enter" />
      {settings.supportsFixTask && <CheckboxField label="Create Fix Task after save" name="recFixTask" checked={form.createFixTask} disabled={disabled} onChange={(v) => onChange({ createFixTask: v })} />}
    </>
  );
}

// ---- Tab 2: AI Suggestion (optional) ----

interface AiProps {
  websiteId: string;
  auditId?: string;
  pageUrl: string;
  disabled: boolean;
  aiEnabled: boolean;
  draft: AiDraft;
  onDraft: (patch: Partial<AiDraft>) => void;
  /** "Use Suggestion": copies the edited preview into the form. It is never saved as approved. */
  onUse: (s: { title: string; metaDescription: string; content: string }) => void;
  used: boolean;
}

export function AiTab({ websiteId, auditId, pageUrl, disabled, aiEnabled, draft, onDraft, onUse, used }: AiProps) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [usageVersion, setUsageVersion] = useState(0);
  const usage = useRequest(`form-usage|${websiteId}|${usageVersion}`, (signal) => getAiUsage(websiteId, signal));
  const settledUrl = pageUrl.trim();

  const generate = async () => {
    if (busy) return;
    let validUrl = false;
    try { validUrl = ['http:', 'https:'].includes(new URL(settledUrl).protocol); } catch { validUrl = false; }
    if (!validUrl) { setError('Enter a valid page URL on the Basic Information tab first.'); return; }
    if (draft.type === 'CustomPrompt' && !draft.prompt.trim()) { setError('Enter your prompt.'); return; }
    if (draft.context.length > AI_CONTEXT_MAX) { setError(`Page context can have at most ${AI_CONTEXT_MAX} characters.`); return; }
    setBusy(true);
    setError(null);
    try {
      const r = await generateAiSuggestion(
        websiteId,
        { type: draft.type, auditId, pageUrl: settledUrl, keywords: draft.keywords, context: draft.context, prompt: draft.type === 'CustomPrompt' ? draft.prompt : undefined, tone: draft.tone, length: draft.length, includePageFacts: draft.includeFacts },
        newIdempotencyKey(),
      );
      onDraft({ result: r, title: r.title ?? '', meta: r.metaDescription ?? '', content: r.content });
      setUsageVersion((v) => v + 1);
    } catch (e) {
      setError(recErrorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  // PLAN-FREE-001: generation calls a paid AI provider.
  const aiLocked = usePlanFeature(PAID_FEATURE.ai).locked;
  const off = disabled || busy || !aiEnabled || aiLocked;
  return (
    <>
      {aiLocked && <PaidFeatureNotice compact title="AI suggestions" />}
      {!aiLocked && !aiEnabled && <Alert variant="info">AI-assisted suggestions are turned off in the recommendation settings.</Alert>}
      <Alert variant="info">AI output is a suggestion. You can edit it before using it, and it is never saved as approved or published.</Alert>
      <SelectField label="Generation type" name="formAiType" value={draft.type} options={AI_TYPES.map((t) => ({ value: t.key, label: t.label }))} disabled={off} onChange={(v) => onDraft({ type: v as AiGenerationType })} />
      <ChipInput label="Target keywords" name="formAiKeywords" values={draft.keywords} onChange={(keywords) => onDraft({ keywords })} disabled={off} placeholder="Type a keyword and press Enter" />
      {draft.type === 'CustomPrompt' && <TextAreaField label="Prompt" name="formAiPrompt" value={draft.prompt} onChange={(v) => onDraft({ prompt: v })} disabled={off} />}
      <TextAreaField label="Page context (optional)" name="formAiContext" value={draft.context} maxLength={AI_CONTEXT_MAX} onChange={(v) => onDraft({ context: v })} disabled={off} hint="Treated as untrusted input." />
      <div className="so-rec__row2">
        <SelectField label="Tone" name="formAiTone" value={draft.tone} options={AI_TONES.map((t) => ({ value: t, label: t }))} disabled={off} onChange={(v) => onDraft({ tone: v as AiTone })} />
        <SelectField label="Output length" name="formAiLength" value={draft.length} options={AI_LENGTHS.map((t) => ({ value: t, label: t }))} disabled={off} onChange={(v) => onDraft({ length: v as AiLength })} />
      </div>
      <CheckboxField label="Include page facts" name="formAiFacts" checked={draft.includeFacts} onChange={(v) => onDraft({ includeFacts: v })} disabled={off} />
      <AiUsageSummary usage={usage.data} title="AI usage" />
      {error && <Alert variant="error">{error}</Alert>}
      <div className="so-rec__btnrow">
        <Button type="button" variant="primary" onClick={() => void generate()} disabled={off}>{busy ? 'Generating…' : draft.result ? 'Regenerate' : 'Generate AI Suggestion'}</Button>
      </div>

      {draft.result && (
        <section aria-label="Generated suggestion preview" className="so-rec__preview">
          <h4 className="so-card__title">Generated suggestion <span className="so-rec__kind">AI suggestion</span></h4>
          <p className="so-text-muted so-small">Type: {recLabel(draft.result.type)} · Credits used: {draft.result.creditsUsed}</p>
          {(draft.result.title !== null || draft.result.metaDescription !== null) && (
            <>
              <TextAreaField label="Title (suggestion)" name="formAiOutTitle" rows={2} value={draft.title} onChange={(v) => onDraft({ title: v })} disabled={disabled} />
              <TextAreaField label="Meta description (suggestion)" name="formAiOutMeta" rows={3} value={draft.meta} onChange={(v) => onDraft({ meta: v })} disabled={disabled} />
            </>
          )}
          <TextAreaField label="Content (suggestion)" name="formAiOutContent" rows={6} value={draft.content} onChange={(v) => onDraft({ content: v })} disabled={disabled} />
          {draft.result.explanation && <p className="so-rec__text"><strong>Explanation:</strong> {draft.result.explanation}</p>}
          <div className="so-rec__btnrow">
            <Button type="button" onClick={() => onUse({ title: draft.title, metaDescription: draft.meta, content: draft.content })} disabled={disabled}>Use Suggestion</Button>
            {used && <span role="status" className="so-text-muted so-small">Suggestion added to this recommendation. Review it on the Review tab.</span>}
          </div>
        </section>
      )}
    </>
  );
}

// ---- Tab 6: Review ----

interface ReviewProps {
  form: FormState;
  source: RecSource;
  evidenceTitles: string[];
  issueTitles: string[];
}

export function ReviewTab({ form, source, evidenceTitles, issueTitles }: ReviewProps) {
  return (
    <>
      <dl className="so-rec__facts">
        <dt>Page URL</dt><dd>{form.pageUrl || '—'}</dd>
        <dt>Recommendation type</dt><dd>{recLabel(form.type)}</dd>
        <dt>Priority</dt><dd>{form.priority}</dd>
        <dt>Recommendation</dt><dd className="so-rec__text">{form.title || '—'}</dd>
        <dt>Status</dt><dd>{recLabel(form.status)}</dd>
        <dt>Source</dt><dd>{recLabel(source)}</dd>
        <dt>Linked evidence</dt><dd>{evidenceTitles.length === 0 ? 'None' : evidenceTitles.join('; ')}</dd>
        <dt>Related issues</dt><dd>{issueTitles.length === 0 ? 'None' : issueTitles.join('; ')}</dd>
        <dt>AI-generated content</dt><dd>{form.ai ? <span className="so-rec__kind">Includes an AI suggestion (not approved)</span> : 'No'}</dd>
      </dl>
      {form.ai && <p className="so-rec__text so-text-muted">{[form.ai.title, form.ai.metaDescription, form.ai.content].filter(Boolean).join(' · ')}</p>}
    </>
  );
}
