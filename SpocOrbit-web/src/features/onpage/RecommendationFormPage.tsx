import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { ArrowLeft } from '../../components/icons';
import { showToast } from '../../components/Toast';
import { newIdempotencyKey } from '../../api/verificationApi';
import {
  createRecommendation, getPageEvidence, getRecommendation, getRecommendationEvidence, getRecommendationSettings, listRecommendationIssues, updateRecommendation,
} from '../../api/recommendationsApi';
import type { RecDetail, RecEvidence, RecSource, RecStatus, RecType } from '../../types/recommendations';
import { isGuid } from '../problems/lib/problemSearch';
import { ONPAGE_PATH, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { useDebouncedValue, useRequest } from './pageFacts/hooks';
import { EvidenceView, IssuesView } from './recommendations/EvidenceViews';
import { AiTab, BasicTab, ReviewTab, emptyAiDraft, toInput, type AiDraft, type FormState } from './recommendations/RecommendationFormTabs';
import { RecTabs } from './recommendations/RecTabs';
import { VersionsView } from './recommendations/VersionsView';
import { can, fieldErrorsOf, recDashboardPath, recDetailPath, recErrorMessage, recFixTaskPath, validateRecommendation, type RecErrors } from './recommendations/lib';
import { useAssignees } from './recommendations/useAssignees';
import { useUnsavedGuard } from './recommendations/useUnsavedGuard';

// FE-ON-011.4: Create / Edit Recommendation with six tabs. All values live here, so they survive switching tabs. Validation is local and field-level;
// the server's field errors are shown on the same fields. Saving never approves or publishes anything: status and source are decided by the server.

type FormTab = 'basic' | 'ai' | 'evidence' | 'issues' | 'versions' | 'review';
const FORM_TABS: ReadonlyArray<{ key: FormTab; label: string }> = [
  { key: 'basic', label: 'Basic Information' },
  { key: 'ai', label: 'AI Suggestion (Optional)' },
  { key: 'evidence', label: 'Evidence' },
  { key: 'issues', label: 'Related Issues' },
  { key: 'versions', label: 'Versions' },
  { key: 'review', label: 'Review' },
];

interface Prefill { pageUrl?: string; type?: RecType; aiSuggestion?: { title: string | null; metaDescription: string | null; content: string | null } }

const fromDetail = (d: RecDetail): FormState => ({
  pageUrl: d.pageUrl, type: d.type, priority: d.priority, title: d.title, notes: d.notes ?? '', status: d.status, assigneeId: d.assigneeId ?? '', tags: d.tags,
  createFixTask: false, evidenceIds: d.linkedEvidenceIds, issueIds: d.linkedIssueIds,
  ai: d.aiSuggestion ? { title: d.aiSuggestion.title ?? '', metaDescription: d.aiSuggestion.metaDescription ?? '', content: d.aiSuggestion.content ?? '' } : null,
});

const isHttpUrl = (v: string) => {
  try {
    return ['http:', 'https:'].includes(new URL(v).protocol);
  } catch {
    return false;
  }
};

export function RecommendationFormPage() {
  const { recommendationId } = useParams();
  const edit = !!recommendationId;
  const [params] = useSearchParams();
  const location = useLocation();
  const navigate = useNavigate();
  const websiteId = params.get('websiteId') ?? undefined;
  const auditId = params.get('auditId') ?? undefined;
  const valid = isGuid(websiteId) && (!edit || isGuid(recommendationId));
  const prefill = (location.state as { prefill?: Prefill } | null)?.prefill;

  const settings = useRequest(valid ? `form-settings|${websiteId}` : null, (signal) => getRecommendationSettings(websiteId!, signal));
  const detail = useRequest(valid && edit ? `form-detail|${websiteId}|${recommendationId}` : null, (signal) => getRecommendation(websiteId!, recommendationId!, signal));
  const assignees = useAssignees(settings.data?.supportsAssignee ?? false);

  const [form, setForm] = useState<FormState | null>(null);
  const [initial, setInitial] = useState('');
  const [tab, setTab] = useState<FormTab>('basic');
  const [seen, setSeen] = useState<ReadonlySet<FormTab>>(() => new Set<FormTab>(['basic']));
  const [errors, setErrors] = useState<RecErrors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [ai, setAi] = useState<AiDraft>(emptyAiDraft);
  const lock = useRef(false);
  // The idempotency key follows the request body: a retried identical save repeats the key, an edited one gets a new key.
  const keyRef = useRef<{ body: string; key: string } | null>(null);

  // Initialise once the data the form starts from has loaded.
  useEffect(() => {
    if (form) return;
    if (edit) {
      if (!detail.data) return;
      const f = fromDetail(detail.data);
      setForm(f);
      setInitial(JSON.stringify(f));
      return;
    }
    if (!settings.data) return;
    const s = settings.data;
    const f: FormState = {
      pageUrl: prefill?.pageUrl ?? '', type: prefill?.type ?? 'TitleMeta', priority: s.defaultPriority, title: '', notes: '', status: s.defaultStatus, assigneeId: s.defaultAssigneeId ?? '',
      tags: [], createFixTask: s.supportsFixTask && s.createFixTaskByDefault, evidenceIds: [], issueIds: [],
      ai: prefill?.aiSuggestion ? { title: prefill.aiSuggestion.title ?? '', metaDescription: prefill.aiSuggestion.metaDescription ?? '', content: prefill.aiSuggestion.content ?? '' } : null,
    };
    setForm(f);
    // A prefilled suggestion counts as an unsaved change; a blank form does not.
    setInitial(prefill ? '' : JSON.stringify(f));
  }, [form, edit, detail.data, settings.data, prefill]);

  const dirty = !!form && JSON.stringify(form) !== initial;
  const guard = useUnsavedGuard(dirty && !saving);

  // Evidence: for a saved recommendation by id, for a new one by page URL (after a short pause, only for a valid URL).
  const pageUrl = useDebouncedValue(form?.pageUrl.trim() ?? '', 500);
  const evidenceKey = seen.has('evidence') || seen.has('issues') || seen.has('review');
  const evidence = useRequest<RecEvidence>(
    valid && evidenceKey && (edit || isHttpUrl(pageUrl)) ? `form-evidence|${websiteId}|${recommendationId ?? pageUrl}` : null,
    (signal) => (edit ? getRecommendationEvidence(websiteId!, recommendationId!, signal) : getPageEvidence(websiteId!, pageUrl, auditId, signal)),
  );
  const issuesEdit = useRequest(valid && edit && seen.has('issues') ? `form-issues|${websiteId}|${recommendationId}` : null, (signal) => listRecommendationIssues(websiteId!, recommendationId!, signal));
  const issuesReq = edit ? issuesEdit : { data: evidence.data?.findings ?? null, loading: evidence.loading, error: evidence.error, reload: evidence.reload };

  const back = edit ? recDetailPath(recommendationId!, websiteId ?? '', auditId) : recDashboardPath(websiteId ?? '', auditId, 'list');
  const d = detail.data;
  const permitted = !edit || (d ? can(d, 'edit') : true);
  const statusOptions: RecStatus[] = edit && d ? Array.from(new Set<RecStatus>([d.status, ...d.allowedStatuses])) : settings.data ? [settings.data.defaultStatus] : [];
  const source: RecSource = d?.source ?? (form?.ai ? 'Ai' : 'Manual');

  const change = (patch: Partial<FormState>) => {
    setForm((f) => (f ? { ...f, ...patch } : f));
    setErrors((e) => {
      const next = { ...e };
      // The form keys that have a validation message share their names with the error keys.
      for (const k of Object.keys(patch)) delete next[k as keyof RecErrors];
      return next;
    });
  };
  const toggle = (key: 'evidenceIds' | 'issueIds') => (id: string) =>
    setForm((f) => (f ? { ...f, [key]: f[key].includes(id) ? f[key].filter((x) => x !== id) : [...f[key], id] } : f));

  const goTab = (t: FormTab) => {
    setSeen((s) => new Set(s).add(t));
    setTab(t);
  };
  const idx = FORM_TABS.findIndex((t) => t.key === tab);

  const save = async () => {
    if (!form || !websiteId || lock.current) return;
    const e = validateRecommendation(form);
    setErrors(e);
    setFormError(null);
    if (Object.keys(e).length > 0) {
      goTab('basic');
      setFormError('Fix the highlighted fields before saving.');
      return;
    }
    lock.current = true;
    setSaving(true);
    try {
      const input = toInput(form, auditId);
      const body = JSON.stringify(input);
      const attempt = keyRef.current?.body === body ? keyRef.current : { body, key: newIdempotencyKey() };
      keyRef.current = attempt;
      const saved = edit ? await updateRecommendation(websiteId, recommendationId!, input) : await createRecommendation(websiteId, input, attempt.key);
      showToast(edit ? 'Recommendation saved.' : 'Recommendation created.');
      const wantsTask = form.createFixTask && can(saved, 'createFixTask');
      navigate(wantsTask ? recFixTaskPath(websiteId, auditId) : recDetailPath(saved.id, websiteId, auditId));
    } catch (err) {
      const fields = fieldErrorsOf(err);
      setErrors(fields);
      if (Object.keys(fields).length > 0) goTab('basic');
      setFormError(recErrorMessage(err));
    } finally {
      lock.current = false;
      setSaving(false);
    }
  };

  const findingTitles = (ids: string[]) => (evidence.data?.findings ?? []).filter((f) => ids.includes(f.id)).map((f) => f.title);

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li so-sm so-sd so-km so-rec">
      <OnPageHeader
        websiteId={websiteId}
        title={edit ? 'Edit Recommendation' : 'Create Recommendation'}
        description="Describe the recommendation, review the evidence and save it. Saving never changes your live website."
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Recommendations', to: recDashboardPath(websiteId ?? '', auditId, 'list') },
          { label: edit ? 'Edit' : 'Create' },
        ]}
      />
      <p><Link to={back} className="so-md__back"><ArrowLeft size={16} /> Back</Link></p>
      {!valid && <Alert variant="error">This link is incomplete. Return to Recommendations and try again.</Alert>}
      {settings.error && <Alert variant="error">{settings.error} <Button type="button" onClick={() => settings.reload()}>Retry</Button></Alert>}
      {detail.error && <Alert variant="error">{detail.error} <Button type="button" onClick={() => detail.reload()}>Retry</Button></Alert>}
      {valid && !form && !settings.error && !detail.error && <div className="so-skeleton" role="status" aria-label="Loading form" />}
      {edit && d && !permitted && <Alert variant="error">You do not have permission to edit this recommendation.</Alert>}

      {form && settings.data && websiteId && permitted && (
        <form noValidate onSubmit={(e) => { e.preventDefault(); void save(); }}>
          {formError && <Alert variant="error">{formError}</Alert>}
          <Card>
            <RecTabs label="Recommendation form" idPrefix="rec-form" tabs={FORM_TABS} active={tab} onSelect={goTab}>
              {tab === 'basic' && <BasicTab form={form} errors={errors} disabled={saving} settings={settings.data} statusOptions={statusOptions} source={source} assignees={assignees} onChange={change} />}
              {tab === 'ai' && (
                <AiTab websiteId={websiteId} auditId={auditId} pageUrl={form.pageUrl} disabled={saving} aiEnabled={settings.data.enableAi} draft={ai} onDraft={(p) => setAi((a) => ({ ...a, ...p }))}
                  used={!!form.ai} onUse={(s) => change({ ai: s, title: form.title.trim() ? form.title : s.title })} />
              )}
              {tab === 'evidence' && (
                !edit && !isHttpUrl(pageUrl)
                  ? <div className="so-empty"><div className="so-empty__title">Enter a page URL first</div><div className="so-text-muted">Evidence is shown for the page on the Basic Information tab.</div></div>
                  : <EvidenceView req={evidence} linking={{ linked: form.evidenceIds, onToggle: toggle('evidenceIds'), disabled: saving, noun: 'Link evidence' }} />
              )}
              {tab === 'issues' && (
                !edit && !isHttpUrl(pageUrl)
                  ? <div className="so-empty"><div className="so-empty__title">Enter a page URL first</div><div className="so-text-muted">Related issues are shown for the page on the Basic Information tab.</div></div>
                  : <IssuesView req={issuesReq} linking={{ linked: form.issueIds, onToggle: toggle('issueIds'), disabled: saving, noun: 'Link issue' }} />
              )}
              {tab === 'versions' && (edit
                ? <VersionsView websiteId={websiteId} recommendationId={recommendationId!} allowRestore={false} />
                : <div className="so-empty"><div className="so-empty__title">No versions yet</div><div className="so-text-muted">Versions will be available after the first save.</div></div>)}
              {tab === 'review' && <ReviewTab form={form} source={source} evidenceTitles={findingTitles(form.evidenceIds)} issueTitles={findingTitles(form.issueIds)} />}
            </RecTabs>
          </Card>

          <div className="so-rec__btnrow so-rec__formfoot">
            <Button type="button" onClick={() => guard.confirmThen(() => navigate(back))} disabled={saving}>Cancel</Button>
            {idx > 0 && <Button type="button" onClick={() => goTab(FORM_TABS[idx - 1].key)} disabled={saving}>Previous Tab</Button>}
            {idx < FORM_TABS.length - 1 && <Button type="button" onClick={() => goTab(FORM_TABS[idx + 1].key)} disabled={saving}>Next Tab</Button>}
            <Button type="submit" variant="primary" disabled={saving}>{saving ? 'Saving…' : 'Save Recommendation'}</Button>
          </div>
        </form>
      )}
      {guard.dialog}
    </div>
  );
}
