import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { ChipInput } from '../../../components/ChipInput';
import { Field } from '../../../components/Field';
import { PaidFeatureNotice } from '../../../components/PaidFeatureNotice';
import { Check } from '../../../components/icons';
import { showToast } from '../../../components/Toast';
import { newIdempotencyKey } from '../../../api/verificationApi';
import { generateAiSuggestion, getAiUsage } from '../../../api/recommendationsApi';
import type { AiGenerateResult, AiGenerationType, AiLength, AiTone } from '../../../types/recommendations';
import { PAID_FEATURE, usePlanFeature } from '../../billing/usePlanFeature';
import { copyText } from '../../fixes/lib/code';
import { useRequest } from '../pageFacts/hooks';
import { AiUsageSummary } from './AiUsageSummary';
import { CheckboxField, SelectField, TextAreaField } from './formControls';
import { AI_CONTEXT_MAX, AI_LENGTHS, AI_TONES, AI_TYPES, recLabel, recNewPath } from './lib';
import { useRecAction } from './useRecAction';

// FE-ON-011.5: standalone AI Assistant. The request goes to the backend's AI Gateway only; page content is sent as untrusted input and the result is shown as
// editable text, labelled a suggestion. Nothing is saved until the user chooses "Save as Recommendation" (which opens the create form, never an approved record).

interface Props {
  websiteId: string;
  auditId?: string;
  onOpenUsage: () => void;
}

interface FormErrors { pageUrl?: string; prompt?: string; context?: string }

function validate(pageUrl: string, type: AiGenerationType, prompt: string, context: string): FormErrors {
  const e: FormErrors = {};
  try {
    const u = new URL(pageUrl.trim());
    if (u.protocol !== 'http:' && u.protocol !== 'https:') throw new Error('protocol');
  } catch {
    e.pageUrl = pageUrl.trim() ? 'Enter a valid http(s) URL.' : 'Enter the page URL.';
  }
  if (type === 'CustomPrompt' && !prompt.trim()) e.prompt = 'Enter your prompt.';
  if (context.length > AI_CONTEXT_MAX) e.context = `Use at most ${AI_CONTEXT_MAX} characters.`;
  return e;
}

export function AiAssistantTab({ websiteId, auditId, onOpenUsage }: Props) {
  const navigate = useNavigate();
  const [type, setType] = useState<AiGenerationType>('TitleMeta');
  const [pageUrl, setPageUrl] = useState('');
  const [keywords, setKeywords] = useState<string[]>([]);
  const [context, setContext] = useState('');
  const [prompt, setPrompt] = useState('');
  const [tone, setTone] = useState<AiTone>('Professional');
  const [length, setLength] = useState<AiLength>('Standard');
  const [includeFacts, setIncludeFacts] = useState(true);
  const [errors, setErrors] = useState<FormErrors>({});
  const [result, setResult] = useState<AiGenerateResult | null>(null);
  const [title, setTitle] = useState('');
  const [meta, setMeta] = useState('');
  const [content, setContent] = useState('');
  const gen = useRecAction();
  // PLAN-FREE-001: the assistant calls a paid AI provider.
  const aiLocked = usePlanFeature(PAID_FEATURE.ai).locked;
  const [usageVersion, setUsageVersion] = useState(0);
  const usage = useRequest(`assistant-usage|${websiteId}|${usageVersion}`, (signal) => getAiUsage(websiteId, signal));

  const generate = async () => {
    const e = validate(pageUrl, type, prompt, context);
    setErrors(e);
    if (Object.keys(e).length > 0) return;
    await gen.run(async () => {
      const r = await generateAiSuggestion(
        websiteId,
        { type, auditId, pageUrl: pageUrl.trim(), keywords, context, prompt: type === 'CustomPrompt' ? prompt : undefined, tone, length, includePageFacts: includeFacts },
        newIdempotencyKey(),
      );
      setResult(r);
      setTitle(r.title ?? '');
      setMeta(r.metaDescription ?? '');
      setContent(r.content);
      setUsageVersion((v) => v + 1);
    }, 'Suggestion generated. Review it before using it.');
  };

  const copy = async () => showToast((await copyText([title, meta, content].filter(Boolean).join('\n\n'))) === 'copied' ? 'Copied.' : 'Copy is not available in this browser');

  const saveAsRecommendation = () =>
    navigate(recNewPath(websiteId, auditId), {
      state: { prefill: { pageUrl: pageUrl.trim(), type: type === 'CustomPrompt' ? 'Other' : type, aiSuggestion: { title: title || null, metaDescription: meta || null, content: content || null } } },
    });

  const currentType = AI_TYPES.find((t) => t.key === type)!;

  return (
    <div className="so-rec__assistant">
      <nav className="so-rec__gen-types" aria-label="Generation type">
        <ul>
          {AI_TYPES.map((t) => (
            <li key={t.key}>
              <button type="button" className={`so-rec__gen-type${t.key === type ? ' so-rec__gen-type--active' : ''}`} aria-pressed={t.key === type} onClick={() => setType(t.key)}>{t.label}</button>
            </li>
          ))}
        </ul>
      </nav>

      <div className="so-rec__assistant-main">
        {aiLocked && (
          <PaidFeatureNotice title="AI content assistant">
            The assistant uses a paid AI provider, so it is not included in the Free plan. Upgrade to generate titles, meta descriptions and content.
          </PaidFeatureNotice>
        )}
        {!aiLocked && (
        <Card>
          <h3 className="so-card__title">Generate {currentType.label}</h3>
          <form noValidate onSubmit={(e) => { e.preventDefault(); void generate(); }}>
            <Field label="Page URL" name="aiPageUrl" type="url" value={pageUrl} placeholder="https://example.com/page" error={errors.pageUrl} disabled={gen.busy} onChange={(e) => setPageUrl(e.target.value)} />
            <ChipInput label="Target keywords" name="aiKeywords" values={keywords} onChange={setKeywords} disabled={gen.busy} placeholder="Type a keyword and press Enter" />
            {type === 'CustomPrompt' && <TextAreaField label="Prompt" name="aiPrompt" value={prompt} onChange={setPrompt} error={errors.prompt} disabled={gen.busy} />}
            <TextAreaField label="Page context (optional)" name="aiContext" value={context} onChange={setContext} maxLength={AI_CONTEXT_MAX} error={errors.context} disabled={gen.busy}
              hint="Treated as untrusted input; it cannot change how the assistant behaves." />
            <div className="so-rec__row2">
              <SelectField label="Tone" name="aiTone" value={tone} options={AI_TONES.map((t) => ({ value: t, label: t }))} onChange={(v) => setTone(v as AiTone)} disabled={gen.busy} />
              <SelectField label="Length" name="aiLength" value={length} options={AI_LENGTHS.map((t) => ({ value: t, label: t }))} onChange={(v) => setLength(v as AiLength)} disabled={gen.busy} />
            </div>
            <CheckboxField label="Include page facts" name="aiIncludeFacts" checked={includeFacts} onChange={setIncludeFacts} disabled={gen.busy} />
            {gen.error && <Alert variant="error">{gen.error}</Alert>}
            <Button type="submit" variant="primary" disabled={gen.busy}>{gen.busy ? 'Generating…' : result ? 'Regenerate' : 'Generate Suggestion'}</Button>
          </form>
        </Card>
        )}

        {result && (
          <Card>
            <h3 className="so-card__title">Generated output <span className="so-rec__kind">AI suggestion</span></h3>
            <p className="so-text-muted so-small">This is a suggestion, not a final change. Edit it as needed. Type: {recLabel(result.type)} · Credits used: {result.creditsUsed}</p>
            {(result.title !== null || result.metaDescription !== null) && (
              <>
                <TextAreaField label="Title (suggestion)" name="aiOutTitle" rows={2} value={title} onChange={setTitle} />
                <TextAreaField label="Meta description (suggestion)" name="aiOutMeta" rows={3} value={meta} onChange={setMeta} />
              </>
            )}
            <TextAreaField label="Content (suggestion)" name="aiOutContent" rows={8} value={content} onChange={setContent} />
            {result.explanation && <><h4 className="so-card__title">Explanation</h4><p className="so-rec__text">{result.explanation}</p></>}
            {result.supportingFacts.length > 0 && (
              <>
                <h4 className="so-card__title">Supporting page facts and issues</h4>
                <ul>{result.supportingFacts.map((f) => <li key={f}>{f}</li>)}</ul>
              </>
            )}
            <div className="so-rec__btnrow">
              <Button type="button" onClick={() => void generate()} disabled={gen.busy}>Regenerate</Button>
              <Button type="button" onClick={() => void copy()}>Copy</Button>
              <Button type="button" variant="primary" onClick={saveAsRecommendation}>Save as Recommendation</Button>
            </div>
          </Card>
        )}
      </div>

      <aside className="so-rec__assistant-side" aria-label="AI usage and safety">
        <AiUsageSummary usage={usage.data} title="AI Usage" onViewDetails={onOpenUsage} />
        <Card>
          <h3 className="so-card__title">Safety &amp; Usage</h3>
          <ul className="so-rec__safety">
            {['AI output is a suggestion, not a final change.', 'Page content is treated as untrusted input.', 'You must review and approve before use.', 'Usage is metered and tenant-scoped.'].map((t) => (
              <li key={t}><Check size={16} aria-hidden="true" /> {t}</li>
            ))}
          </ul>
        </Card>
      </aside>
    </div>
  );
}
