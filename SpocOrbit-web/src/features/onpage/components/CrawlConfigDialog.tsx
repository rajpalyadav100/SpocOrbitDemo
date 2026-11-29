import { useState, type FormEvent } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Dialog } from '../../../components/Dialog';
import { Field } from '../../../components/Field';
import { toErrorMessage } from '../../../api/client';
import { saveCrawlConfiguration } from '../../../api/crawlApi';
import { isValid, type Errors } from '../../auth/validation';
import type { CrawlConfiguration, PostCrawlAnalysis } from '../../../types/crawl';
import { bytesToMb, secondsToMinutes } from '../lib';
import { POST_CRAWL, effectivePostCrawl } from '../postCrawl';

interface Props {
  websiteId: string;
  config: CrawlConfiguration;
  onClose: () => void;
  onSaved: () => void;
}

type Key = 'maxPages' | 'maxDepth' | 'timeLimitMinutes' | 'maxPageSizeMb' | 'maxConcurrency' | 'requestsPerHostSecond';

const FIELDS: Array<{ key: Key; label: string; integer: boolean }> = [
  { key: 'maxPages', label: 'Max Pages', integer: true },
  { key: 'maxDepth', label: 'Max Depth', integer: true },
  { key: 'timeLimitMinutes', label: 'Time Limit (minutes)', integer: false },
  { key: 'maxPageSizeMb', label: 'Max Page Size (MB)', integer: false },
  { key: 'maxConcurrency', label: 'Concurrency (threads)', integer: true },
  { key: 'requestsPerHostSecond', label: 'Rate Limit per host (req/sec)', integer: false },
];

function isHttpUrl(value: string): boolean {
  try {
    const u = new URL(value);
    return u.protocol === 'http:' || u.protocol === 'https:';
  } catch {
    return false;
  }
}

/** Limits in the units shown to the user (the API stores seconds and bytes). */
const toDisplay = (l: CrawlConfiguration['limits']): Record<Key, number> => ({
  maxPages: l.maxPages,
  maxDepth: l.maxDepth,
  timeLimitMinutes: secondsToMinutes(l.timeLimitSeconds),
  maxPageSizeMb: bytesToMb(l.maxPageSizeBytes),
  maxConcurrency: l.maxConcurrency,
  requestsPerHostSecond: l.requestsPerHostSecond,
});

/** Edit form for the limits. The server stays the authority: its maxima and messages are shown, never bypassed. */
export function CrawlConfigDialog({ websiteId, config, onClose, onSaved }: Props) {
  const max = toDisplay(config.serverMaximums);
  const [values, setValues] = useState<Record<Key, string>>(() => {
    const d = toDisplay(config.limits);
    return Object.fromEntries(FIELDS.map((f) => [f.key, String(d[f.key])])) as Record<Key, string>;
  });
  const [seedText, setSeedText] = useState(config.seedUrls.join('\n'));
  // DG-ON-XXX: always shown; starts from the website's selection, or the backend default when the API did not send one.
  const [postCrawl, setPostCrawl] = useState<Set<PostCrawlAnalysis>>(() => new Set(effectivePostCrawl(config)));
  const togglePostCrawl = (code: PostCrawlAnalysis) =>
    setPostCrawl((s) => {
      const next = new Set(s);
      if (next.has(code)) next.delete(code);
      else next.add(code);
      return next;
    });
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const validate = (): Errors => {
    const next: Errors = {};
    for (const f of FIELDS) {
      const raw = values[f.key].trim();
      const n = Number(raw);
      if (raw === '') next[f.key] = `${f.label} is required.`;
      else if (!Number.isFinite(n)) next[f.key] = 'Enter a number.';
      else if (f.integer && !Number.isInteger(n)) next[f.key] = 'Enter a whole number.';
      else if (!(n > 0)) next[f.key] = 'Must be greater than 0.';
      else if (n > max[f.key]) next[f.key] = `Your plan allows at most ${max[f.key]}.`;
    }
    const bad = seedLines().findIndex((u) => !isHttpUrl(u));
    if (bad >= 0) next.seedUrls = `Seed URL #${bad + 1} must be an absolute http or https URL.`;
    return next;
  };

  const seedLines = () => seedText.split('\n').map((l) => l.trim()).filter(Boolean);

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (saving) return;
    const found = validate();
    setErrors(found);
    setFormError(null);
    if (!isValid(found)) return;
    setSaving(true);
    try {
      await saveCrawlConfiguration(websiteId, config.configurationId, {
        limits: {
          maxPages: Number(values.maxPages),
          maxDepth: Number(values.maxDepth),
          timeLimitSeconds: Math.round(Number(values.timeLimitMinutes) * 60),
          maxPageSizeBytes: Math.round(Number(values.maxPageSizeMb) * 1024 * 1024),
          maxConcurrency: Number(values.maxConcurrency),
          requestsPerHostSecond: Number(values.requestsPerHostSecond),
        },
        seedUrls: seedLines(),
        postCrawlAnalyses: POST_CRAWL.map((p) => p.code).filter((c) => postCrawl.has(c)),
      });
      onSaved();
    } catch (err) {
      setFormError(toErrorMessage(err));
    } finally {
      setSaving(false);
    }
  };

  return (
    <Dialog title="Edit crawl configuration" onClose={saving ? () => undefined : onClose}>
      <form noValidate onSubmit={(e) => void onSubmit(e)}>
        {formError && <Alert variant="error">{formError}</Alert>}
        {FIELDS.map((f) => (
          <Field
            key={f.key}
            label={f.label}
            name={`crawl-config-${f.key}`}
            type="number"
            value={values[f.key]}
            hint={`Maximum ${max[f.key]}`}
            error={errors[f.key]}
            disabled={saving}
            onChange={(e) => setValues((v) => ({ ...v, [f.key]: e.target.value }))}
          />
        ))}
        <div className="mb-3">
          <label htmlFor="crawl-config-seedUrls" className="so-label d-block">Seed URLs</label>
          <textarea
            id="crawl-config-seedUrls"
            name="crawl-config-seedUrls"
            className={`so-field ${errors.seedUrls ? 'so-field--error' : ''}`.trim()}
            rows={4}
            value={seedText}
            disabled={saving}
            placeholder={'https://example.com/products\nhttps://example.com/blog'}
            aria-invalid={errors.seedUrls ? true : undefined}
            aria-describedby="crawl-config-seedUrls-hint"
            onChange={(e) => setSeedText(e.target.value)}
          />
          <div id="crawl-config-seedUrls-hint" className={errors.seedUrls ? 'so-field-error' : 'so-text-muted mt-1'} style={errors.seedUrls ? undefined : { fontSize: '0.8rem' }}>
            {errors.seedUrls ?? 'One URL per line, on this website or an allowed domain.'}
          </div>
        </div>
        <fieldset className="mb-3" aria-describedby="crawl-config-postCrawl-hint">
            <legend className="so-label d-block" style={{ fontSize: 'inherit' }}>Run automatically after each crawl</legend>
            <div id="crawl-config-postCrawl-hint" className="so-text-muted mb-2" style={{ fontSize: '0.8rem' }}>
              Applies to scheduled and manual crawls. Unchecked analyses can still be run from their tabs.
            </div>
            {POST_CRAWL.map((p) => (
              <div key={p.code} className="form-check">
                <input
                  id={`crawl-config-postCrawl-${p.code}`}
                  type="checkbox"
                  className="form-check-input"
                  checked={postCrawl.has(p.code)}
                  disabled={saving}
                  onChange={() => togglePostCrawl(p.code)}
                />
                <label htmlFor={`crawl-config-postCrawl-${p.code}`} className="form-check-label">
                  {p.label}
                  {p.hint && <span className="so-text-muted d-block" style={{ fontSize: '0.8rem' }}>{p.hint}</span>}
                </label>
              </div>
            ))}
          </fieldset>
        <div className="so-dialog__foot">
          <Button type="submit" variant="primary" disabled={saving}>{saving ? 'Saving…' : 'Save'}</Button>
          <Button type="button" onClick={onClose} disabled={saving}>Cancel</Button>
        </div>
      </form>
    </Dialog>
  );
}
