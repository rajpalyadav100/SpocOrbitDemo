import { useRef, useState, type FormEvent } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Dialog } from '../../../components/Dialog';
import { Field } from '../../../components/Field';
import { showToast } from '../../../components/Toast';
import { createKeywordMapping, getKeywordMapping, updateKeywordMapping } from '../../../api/keywordMappingApi';
import type { KmIntent, KmKeyword, KmKeywordMetrics, KmMapping, KmMappingDetail } from '../../../types/keywordMapping';
import { useRequest } from '../pageFacts/hooks';
import { safeHttpUrl } from '../pageFacts/lib';
import { KeywordSelector } from './KeywordSelector';
import { INTENTS, fieldErrorsOf, kmErrorMessage, metricText, validateMapping, type MappingErrors } from './lib';

// FE-ON-010.3: Add / Edit / View a keyword mapping. One active primary keyword (single selection), any number of secondary keywords.
// Metrics are the backend's and are shown as "Unavailable" when it sent none. Backend validation messages are placed next to their field.

export type MappingDialogMode = 'add' | 'edit' | 'view';

interface Props {
  mode: MappingDialogMode;
  /** The table row: for Add it is absent, for Edit/View it identifies the mapping (its `id` is null for a page that has none yet). */
  row?: KmMapping;
  websiteId: string;
  auditId: string;
  websiteUrl: string;
  onClose: () => void;
  /** Runs after the backend accepted the change, so the caller reloads its data. */
  onSaved: () => void;
}

const asKeyword = (keyword: string, m?: KmKeywordMetrics | null): KmKeyword => ({
  keyword, searchVolume: m?.searchVolume ?? null, difficulty: m?.difficulty ?? null, rankingPosition: m?.rankingPosition ?? null, rankingUrl: m?.rankingUrl ?? null,
});

function Metrics({ keyword }: { keyword: KmKeyword }) {
  const url = safeHttpUrl(keyword.rankingUrl);
  return (
    <dl className="so-crawl__dl so-md__facts so-km__metrics" aria-label={`Metrics for ${keyword.keyword}`}>
      <div><dt>Search volume</dt><dd>{metricText(keyword.searchVolume)}</dd></div>
      <div><dt>Keyword difficulty</dt><dd>{metricText(keyword.difficulty)}</dd></div>
      <div><dt>Current ranking position</dt><dd>{metricText(keyword.rankingPosition)}</dd></div>
      <div><dt>Ranking URL</dt><dd>{url ? <a href={url} target="_blank" rel="noopener noreferrer">{keyword.rankingUrl}</a> : 'Unavailable'}</dd></div>
    </dl>
  );
}

interface FormProps extends Props {
  detail: KmMappingDetail | null;
}

function Form({ mode, row, detail, websiteId, auditId, websiteUrl, onClose, onSaved }: FormProps) {
  const readOnly = mode === 'view';
  const mappingId = row?.id ?? null;
  const [pageUrl, setPageUrl] = useState(row?.pageUrl ?? '');
  const [primary, setPrimary] = useState<KmKeyword[]>(row?.primaryKeyword ? [asKeyword(row.primaryKeyword, detail?.primaryMetrics)] : []);
  const [secondary, setSecondary] = useState<KmKeyword[]>((row?.secondaryKeywords ?? []).map((k) => asKeyword(k)));
  const [intent, setIntent] = useState<KmIntent | ''>(row?.intent ?? '');
  const [notes, setNotes] = useState(detail?.notes ?? '');
  const [errors, setErrors] = useState<MappingErrors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const inFlight = useRef(false);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    if (inFlight.current || readOnly) return;
    const input = {
      pageUrl: pageUrl.trim(), primaryKeyword: primary[0]?.keyword ?? '', secondaryKeywords: secondary.map((k) => k.keyword), intent: intent || null,
      ...(notes.trim() ? { notes: notes.trim() } : {}),
    };
    const found = validateMapping(input, websiteUrl);
    setErrors(found);
    setFormError(null);
    if (Object.keys(found).length > 0) return;
    inFlight.current = true;
    setBusy(true);
    try {
      if (mappingId) await updateKeywordMapping(websiteId, auditId, mappingId, input);
      else await createKeywordMapping(websiteId, auditId, input);
      showToast(mappingId ? 'Mapping updated.' : 'Mapping saved.');
      onSaved();
    } catch (err) {
      const fields = fieldErrorsOf(err);
      setErrors(fields);
      // Field messages stay next to their field; anything else (409 duplicates, 403, 5xx) goes to the form-level alert.
      if (Object.keys(fields).length === 0) setFormError(kmErrorMessage(err));
    } finally {
      inFlight.current = false;
      setBusy(false);
    }
  };

  const title = mode === 'add' ? 'Add keyword mapping' : mode === 'edit' ? 'Edit keyword mapping' : 'Keyword mapping details';
  return (
    <Dialog title={title} onClose={busy ? () => undefined : onClose}>
      <form noValidate onSubmit={(e) => void submit(e)} className="so-km__form">
        {formError && <Alert variant="error">{formError}</Alert>}

        <fieldset className="so-km__group" disabled={busy}>
          <legend className="so-km__legend">Page information</legend>
          <Field label="Page URL" name="km-page-url" value={pageUrl} disabled={mode !== 'add'} placeholder="https://example.com/page" error={errors.pageUrl}
            hint={mode === 'add' ? 'Must be a page of the selected website.' : undefined} onChange={(e) => setPageUrl(e.target.value)} />
          <p className="so-small mb-3"><span className="so-label">Page title: </span>{row?.pageTitle || <span className="so-text-muted">Unavailable</span>}</p>
        </fieldset>

        <fieldset className="so-km__group" disabled={busy}>
          <legend className="so-km__legend">Keyword assignment</legend>
          <KeywordSelector id="km-primary" label="Primary keyword" noun="primary keyword" mode="single" selected={primary} onChange={setPrimary} websiteId={websiteId} auditId={auditId}
            error={errors.primaryKeyword} disabled={readOnly} hint="A page has one primary keyword. Use Replace to change it." />
          {primary[0] && <Metrics keyword={primary[0]} />}
          <KeywordSelector id="km-secondary" label="Secondary keywords" noun="secondary keyword" mode="multi" selected={secondary} onChange={setSecondary} websiteId={websiteId} auditId={auditId}
            error={errors.secondaryKeywords} disabled={readOnly} excluded={primary.map((k) => k.keyword)} />
          <div className="mb-3">
            <label htmlFor="km-intent" className="so-label d-block">Search intent</label>
            <select id="km-intent" className={`so-field ${errors.intent ? 'so-field--error' : ''}`.trim()} value={intent} disabled={readOnly} aria-invalid={errors.intent ? true : undefined}
              aria-describedby={errors.intent ? 'km-intent-error' : undefined} onChange={(e) => setIntent(e.target.value as KmIntent | '')}>
              <option value="">Not specified</option>
              {INTENTS.map((i) => <option key={i} value={i}>{i}</option>)}
            </select>
            {errors.intent && <div id="km-intent-error" className="so-field-error">{errors.intent}</div>}
          </div>
          <div className="mb-3">
            <label htmlFor="km-notes" className="so-label d-block">Mapping notes</label>
            <textarea id="km-notes" className={`so-field ${errors.notes ? 'so-field--error' : ''}`.trim()} rows={3} value={notes} disabled={readOnly} aria-invalid={errors.notes ? true : undefined}
              aria-describedby={errors.notes ? 'km-notes-error' : undefined} onChange={(e) => setNotes(e.target.value)} />
            {errors.notes && <div id="km-notes-error" className="so-field-error">{errors.notes}</div>}
          </div>
        </fieldset>

        <div className="so-dialog__foot">
          {!readOnly && <Button type="submit" variant="primary" disabled={busy}>{busy ? 'Saving…' : 'Save Mapping'}</Button>}
          <Button type="button" onClick={onClose} disabled={busy}>{readOnly ? 'Close' : 'Cancel'}</Button>
        </div>
      </form>
    </Dialog>
  );
}

/** Loads the mapping's notes and primary-keyword metrics first (Edit / View of an existing mapping), then shows the form with them. */
export function MappingFormDialog(props: Props) {
  const mappingId = props.row?.id ?? null;
  const detail = useRequest(mappingId ? `km-mapping|${props.websiteId}|${props.auditId}|${mappingId}` : null, (signal) => getKeywordMapping(props.websiteId, props.auditId, mappingId!, signal));

  if (mappingId && detail.loading) {
    return (
      <Dialog title="Keyword mapping" onClose={props.onClose}>
        <div className="so-skeleton" role="status" aria-label="Loading mapping" />
      </Dialog>
    );
  }
  if (mappingId && detail.error) {
    return (
      <Dialog title="Keyword mapping" onClose={props.onClose}>
        <Alert variant="error">{detail.error}</Alert>
        <div className="so-dialog__foot"><Button onClick={props.onClose}>Close</Button></div>
      </Dialog>
    );
  }
  return <Form {...props} detail={detail.data} />;
}
