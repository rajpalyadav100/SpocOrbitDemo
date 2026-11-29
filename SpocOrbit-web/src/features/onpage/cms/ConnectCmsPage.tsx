import { useRef, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { useAppSelector } from '../../../app/hooks';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Field } from '../../../components/Field';
import { showToast } from '../../../components/Toast';
import { createCmsConnection, deleteCmsConnection, testCmsConnection } from '../../../api/cmsApi';
import { newIdempotencyKey } from '../../../api/verificationApi';
import type { CmsProvider, CmsTestResult } from '../../../types/cms';
import { CmsPage, NoPermission, type CmsCtx } from './Bits';
import { TEST_FAILURE_TEXT, cmsConnectionsPath, cmsErrorMessage, formatOps } from './lib';

// DG-ON-015 (FE-ON-015.2): Connect CMS in three screens (provider, details, test & save). Providers and their operations, auth methods and
// credential fields all come from the backend contract. The only credential value entered here is a REFERENCE (the name of a secret held in the
// server secret store), kept in `creds` until the create call, cleared right after it, and never put in a URL, storage or log. Assumption: the backend stores a new connection as not-yet-connected until it is tested, so "Test" creates it
// and "Save" confirms it; a failed test deletes it again so no half-saved connection stays behind.

const STEPS = ['Select Provider', 'Connection Details', 'Test & Save'];

interface Errors { [k: string]: string | undefined }

function validate(v: { name: string; websiteId: string; provider?: CmsProvider; ident: string; authMethod: string; creds: Record<string, string> }): Errors {
  const e: Errors = {};
  if (!v.name.trim()) e.name = 'Connection name is required.';
  if (!v.websiteId) e.website = 'Select a website.';
  if (!v.provider) e.provider = 'Select a CMS provider.';
  if (v.provider?.requiresSiteIdentifier && !v.ident.trim()) e.ident = 'CMS website identifier is required for this provider.';
  if (!v.authMethod) e.auth = 'Select an authentication method.';
  v.provider?.credentialFields.forEach((f) => { if (!v.creds[f.key]?.trim()) e[`cred-${f.key}`] = `${f.label} is required.`; });
  return e;
}

function Body({ websiteId, access, providers }: CmsCtx) {
  const navigate = useNavigate();
  const websites = useAppSelector((s) => s.websites.items);
  const [step, setStep] = useState(1);
  const [providerKey, setProviderKey] = useState('');
  const [name, setName] = useState('');
  const [site, setSite] = useState(websiteId);
  const [ident, setIdent] = useState('');
  const [authMethod, setAuthMethod] = useState('');
  const [creds, setCreds] = useState<Record<string, string>>({});
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [testing, setTesting] = useState(false);
  const [result, setResult] = useState<CmsTestResult | null>(null);
  const draft = useRef<string | null>(null);
  const busy = useRef(false);
  const key = useRef(newIdempotencyKey());

  const provider = providers.find((p) => p.key === providerKey);
  const connectable = providers.filter((p) => p.available);

  const choose = (p: CmsProvider) => {
    setProviderKey(p.key);
    setAuthMethod(p.authMethods[0]?.key ?? '');
    setCreds({});
    setErrors({});
  };

  const toStep3 = (ev: FormEvent) => {
    ev.preventDefault();
    const e = validate({ name, websiteId: site, provider, ident, authMethod, creds });
    setErrors(e);
    if (Object.keys(e).length === 0) setStep(3);
  };

  const runTest = async () => {
    if (busy.current || !provider) return;
    busy.current = true;
    setTesting(true);
    setFormError(null);
    setResult(null);
    const payload = creds;
    setCreds({}); // the secret is not kept in state any longer than the request needs it
    try {
      const created = await createCmsConnection(
        { name: name.trim(), websiteId: site, providerKey: provider.key, siteIdentifier: provider.requiresSiteIdentifier ? ident.trim() : undefined, authMethod, credentials: payload },
        key.current,
      );
      draft.current = created.id;
      const r = await testCmsConnection(site, created.id);
      setResult(r);
      if (!r.success) await discard();
    } catch (e) {
      setFormError(cmsErrorMessage(e, 'The connection could not be created.'));
      await discard();
    } finally {
      busy.current = false;
      setTesting(false);
    }
  };

  /** Removes a half-saved connection and gets a fresh idempotency key for the next attempt. */
  async function discard() {
    const id = draft.current;
    draft.current = null;
    key.current = newIdempotencyKey();
    if (id) await deleteCmsConnection(site, id).catch(() => undefined);
  }

  const cancel = async () => {
    if (busy.current) return;
    await discard();
    navigate(cmsConnectionsPath(websiteId));
  };

  if (!access.canConnect) return <Card><NoPermission what="connect a CMS" /></Card>;

  const hasCreds = !!provider && provider.credentialFields.every((f) => !!creds[f.key]);
  const canTest = !testing && !draft.current && hasCreds;

  return (
    <Card>
      <ol className="so-rp__steps" aria-label="Connect CMS steps">
        {STEPS.map((s, i) => (
          <li key={s} className={`so-rp__step${i + 1 < step ? ' so-rp__step--done' : ''}${i + 1 === step ? ' so-rp__step--current' : ''}`} aria-current={i + 1 === step ? 'step' : undefined}>
            <span className="so-rp__step-dot" aria-hidden="true">{i + 1}</span>{s}
          </li>
        ))}
      </ol>

      {step === 1 && (
        <>
          {providers.length === 0 && (
            <div className="so-empty"><div className="so-empty__title">No CMS providers available</div><div className="so-text-muted">No CMS provider is approved for this organization yet.</div></div>
          )}
          <div className="so-cms__providers" role="group" aria-label="CMS providers">
            {providers.map((p) => (
              <button
                key={p.key} type="button" className="so-cms__provider" aria-pressed={p.key === providerKey} disabled={!p.available}
                onClick={() => choose(p)}
              >
                {p.logoUrl && <img src={p.logoUrl} alt="" width={32} height={32} />}
                <strong>{p.name}</strong>
                <span className="so-text-muted">{p.description}</span>
                <span>{p.available ? 'Available to connect' : p.unavailableReason ?? 'Not available'}</span>
                <span className="so-text-muted">Operations: {formatOps(p.supportedOperations)}</span>
              </button>
            ))}
          </div>
          {errors.provider && <Alert variant="error">{errors.provider}</Alert>}
          <div className="so-cms__foot">
            <Button type="button" onClick={() => void cancel()}>Cancel</Button>
            <Button type="button" variant="primary" disabled={!provider || connectable.length === 0} onClick={() => setStep(2)}>Continue</Button>
          </div>
        </>
      )}

      {step === 2 && provider && (
        <form noValidate onSubmit={toStep3}>
          <h2 className="so-card__title">Connection Details — {provider.name}</h2>
          <Field label="Connection Name" name="connectionName" value={name} required error={errors.name} onChange={(e) => setName(e.target.value)} />
          <div className="mb-3">
            <label htmlFor="cms-website" className="so-label d-block">Website</label>
            <select id="cms-website" className="so-field" value={site} onChange={(e) => setSite(e.target.value)}>
              {websites.map((w) => <option key={w.id} value={w.id}>{w.name}</option>)}
            </select>
            {errors.website && <div className="so-field__error" role="alert">{errors.website}</div>}
          </div>
          <div className="mb-3">
            <label htmlFor="cms-provider" className="so-label d-block">CMS Provider</label>
            <select id="cms-provider" className="so-field" value={providerKey} onChange={(e) => { const p = providers.find((x) => x.key === e.target.value); if (p) choose(p); }}>
              {connectable.map((p) => <option key={p.key} value={p.key}>{p.name}</option>)}
            </select>
          </div>
          {provider.requiresSiteIdentifier && (
            <Field label="CMS Website Identifier" name="siteIdentifier" value={ident} required error={errors.ident} onChange={(e) => setIdent(e.target.value)} />
          )}
          <div className="mb-3">
            <label htmlFor="cms-auth" className="so-label d-block">Authentication Method</label>
            <select id="cms-auth" className="so-field" value={authMethod} onChange={(e) => setAuthMethod(e.target.value)}>
              {provider.authMethods.map((m) => <option key={m.key} value={m.key}>{m.label}</option>)}
            </select>
            {errors.auth && <div className="so-field__error" role="alert">{errors.auth}</div>}
          </div>
          {provider.credentialFields.map((f) => (
            <Field
              key={f.key} label={f.label} name={`cred-${f.key}`} type={f.secret ? 'password' : 'text'} autoComplete="off" required
              hint={f.hint ?? 'Stored securely by the server. It is never shown again.'} value={creds[f.key] ?? ''} error={errors[`cred-${f.key}`]}
              onChange={(e) => setCreds((c) => ({ ...c, [f.key]: e.target.value }))}
            />
          ))}
          <div className="so-cms__foot">
            <Button type="button" onClick={() => setStep(1)}>Back</Button>
            <Button type="submit" variant="primary">Continue</Button>
          </div>
        </form>
      )}

      {step === 3 && provider && (
        <div>
          <h2 className="so-card__title">Test &amp; Save</h2>
          <p>Connection <strong>{name}</strong> to <strong>{provider.name}</strong> for <strong>{websites.find((w) => w.id === site)?.name}</strong>.</p>
          {testing && <div role="status">Testing connection…</div>}
          {formError && <Alert variant="error">{formError}</Alert>}
          {result?.success && <Alert variant="success">Connection successful.{result.message ? ` ${result.message}` : ''}</Alert>}
          {result && !result.success && <Alert variant="error">{TEST_FAILURE_TEXT[result.failure ?? 'Unknown']}</Alert>}
          {!draft.current && !hasCreds && !testing && <p className="so-text-muted">Credentials are cleared after every test attempt. Go back to enter them again.</p>}
          <div className="so-cms__foot">
            <Button type="button" onClick={() => void cancel()} disabled={testing}>Cancel</Button>
            <Button type="button" onClick={() => setStep(2)} disabled={testing || !!result?.success}>Back</Button>
            <Button type="button" onClick={() => void runTest()} disabled={!canTest}>{testing ? 'Testing…' : 'Test Connection'}</Button>
            <Button
              type="button" variant="primary" disabled={!result?.success || testing}
              onClick={() => { showToast('Connection saved'); navigate(cmsConnectionsPath(websiteId)); }}
            >Save Connection</Button>
          </div>
        </div>
      )}
    </Card>
  );
}

export function ConnectCmsPage() {
  return (
    <CmsPage title="Connect a CMS" description="Link your website's CMS to apply approved SEO changes." crumb="Connect CMS" noSelector>
      {(ctx) => <Body {...ctx} />}
    </CmsPage>
  );
}
