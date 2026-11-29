import { Link } from 'react-router-dom';
import { useEffect, useState, type FormEvent } from 'react';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { fetchWebsites, addWebsite, editWebsite, archiveWebsiteThunk } from './websitesSlice';
import { WebsiteVerificationPanel } from './WebsiteVerificationPanel';
import { CrawlStatusPanel } from './CrawlStatusPanel';
import { PageHeader } from '../../components/PageHeader';
import { Card } from '../../components/Card';
import { Field } from '../../components/Field';
import { Button } from '../../components/Button';
import { Alert } from '../../components/Alert';
import type { Website } from '../../types/website';

// Mirror of the server rule: only absolute HTTPS URLs with a dotted host.
function validateUrl(raw: string): string | undefined {
  const value = raw.trim();
  if (!value) return 'Website URL is required.';
  let u: URL;
  try {
    u = new URL(value);
  } catch {
    return 'Enter a valid absolute URL (e.g. https://example.com).';
  }
  if (u.protocol !== 'https:') return 'Only HTTPS URLs are supported.';
  if (!u.hostname.includes('.')) return 'Enter a valid website host (e.g. https://example.com).';
  return undefined;
}

function badgeClass(status: string): string {
  return `so-badge so-badge--${status.toLowerCase()}`;
}

export function WebsitesPage() {
  const dispatch = useAppDispatch();
  const { items, status, error } = useAppSelector((s) => s.websites);

  const [name, setName] = useState('');
  const [url, setUrl] = useState('');
  const [errs, setErrs] = useState<{ name?: string; url?: string }>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [editing, setEditing] = useState<Website | null>(null);
  const [verifying, setVerifying] = useState<Website | null>(null);
  const [crawling, setCrawling] = useState<Website | null>(null);

  useEffect(() => {
    void dispatch(fetchWebsites());
  }, [dispatch]);

  const resetForm = () => {
    setName('');
    setUrl('');
    setErrs({});
    setFormError(null);
    setEditing(null);
  };

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    setFormError(null);
    const nextErrs: { name?: string; url?: string } = {};
    if (!name.trim()) nextErrs.name = 'Website name is required.';
    const urlErr = validateUrl(url);
    if (urlErr) nextErrs.url = urlErr;
    setErrs(nextErrs);
    if (nextErrs.name || nextErrs.url) return;

    setBusy(true);
    try {
      if (editing) {
        await dispatch(editWebsite({ id: editing.id, name: name.trim(), url: url.trim() })).unwrap();
      } else {
        await dispatch(addWebsite({ name: name.trim(), url: url.trim() })).unwrap();
      }
      resetForm();
    } catch (message) {
      setFormError(typeof message === 'string' ? message : 'Could not save the website.');
    } finally {
      setBusy(false);
    }
  };

  const startEdit = (w: Website) => {
    setEditing(w);
    setName(w.name);
    setUrl(w.url);
    setErrs({});
    setFormError(null);
  };

  return (
    <>
      <PageHeader eyebrow="Monitoring" title="Websites" description="Add the sites you want SpocOrbit to monitor." />

      <Card>
        <h3 className="so-card__title">{editing ? 'Edit website' : 'Add a website'}</h3>
        {formError ? <Alert variant="error">{formError}</Alert> : null}
        <form onSubmit={submit} noValidate className="so-website-form">
          <Field label="Name" name="name" placeholder="Marketing site" value={name} error={errs.name}
                 onChange={(e) => setName(e.target.value)} />
          <Field label="URL" name="url" placeholder="https://example.com" value={url} error={errs.url}
                 onChange={(e) => setUrl(e.target.value)} />
          <div className="so-website-form__actions">
            <Button variant="primary" type="submit" disabled={busy}>
              {busy ? 'Saving…' : editing ? 'Save changes' : 'Add website'}
            </Button>
            {editing && <Button type="button" onClick={resetForm} disabled={busy}>Cancel</Button>}
          </div>
        </form>
      </Card>

      <Card>
        <h3 className="so-card__title">Your websites</h3>

        {status === 'loading' && <p className="so-text-muted mb-0">Loading websites…</p>}
        {status === 'error' && <Alert variant="error">{error ?? 'Could not load websites.'}</Alert>}
        {status === 'ready' && items.length === 0 && (
          <div className="so-empty">
            <div className="so-empty__title">No websites yet</div>
            <div className="so-text-muted">Add your first website above to start monitoring it.</div>
          </div>
        )}

        {items.length > 0 && (
          <table className="so-table">
            <thead>
              <tr><th>Website</th><th>Status</th><th>Verification</th><th aria-label="Actions" /></tr>
            </thead>
            <tbody>
              {items.map((w) => (
                <tr key={w.id}>
                  <td>
                    <div className="so-member__name">{w.name}</div>
                    <a className="so-text-muted so-small" href={w.url} target="_blank" rel="noreferrer">{w.url}</a>
                  </td>
                  <td><span className={badgeClass(w.status)}>{w.status}</span></td>
                  <td><span className={badgeClass(w.verificationStatus)}>{w.verificationStatus}</span></td>
                  <td className="so-table__actions">
                    <Link className="so-btn so-btn--ghost so-btn--sm" to={`/websites/${w.id}/problems`}>View problems</Link>
                    <button type="button" className="so-btn so-btn--ghost so-btn--sm" onClick={() => setVerifying(w)}>Verify</button>
                    <button type="button" className="so-btn so-btn--ghost so-btn--sm" onClick={() => setCrawling(w)}>Crawl</button>
                    <button type="button" className="so-btn so-btn--ghost so-btn--sm" onClick={() => startEdit(w)}>Edit</button>
                    <button type="button" className="so-btn so-btn--ghost so-btn--sm"
                            onClick={() => dispatch(archiveWebsiteThunk(w.id))}>Archive</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </Card>

      {verifying && (
        <WebsiteVerificationPanel
          website={verifying}
          onClose={() => setVerifying(null)}
          onVerified={() => { void dispatch(fetchWebsites()); }}
        />
      )}

      {crawling && (
        <CrawlStatusPanel website={crawling} onClose={() => setCrawling(null)} />
      )}
    </>
  );
}
