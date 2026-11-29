import { useEffect, useState } from 'react';
import { Card } from '../../components/Card';
import { Button } from '../../components/Button';
import { Alert } from '../../components/Alert';
import { toErrorMessage } from '../../api/client';
import { getVerificationStatus, issueVerificationToken, verifyWebsite } from '../../api/websitesApi';
import type { Website, VerificationChallenge, VerificationStatus } from '../../types/website';

interface Props {
  website: Website;
  onClose: () => void;
  onVerified: () => void;
}

export function WebsiteVerificationPanel({ website, onClose, onVerified }: Props) {
  const [status, setStatus] = useState<VerificationStatus | null>(null);
  const [challenge, setChallenge] = useState<VerificationChallenge | null>(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);

  const verified = status?.websiteVerificationStatus === 'Verified';

  useEffect(() => {
    let active = true;
    setLoading(true);
    getVerificationStatus(website.id)
      .then((s) => active && setStatus(s))
      .catch((e) => active && setError(toErrorMessage(e)))
      .finally(() => active && setLoading(false));
    return () => { active = false; };
  }, [website.id]);

  const getCode = async () => {
    setBusy(true);
    setError(null);
    try {
      setChallenge(await issueVerificationToken(website.id));
    } catch (e) {
      setError(toErrorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  const runVerify = async () => {
    setBusy(true);
    setError(null);
    try {
      const s = await verifyWebsite(website.id);
      setStatus(s);
      if (s.websiteVerificationStatus === 'Verified') onVerified();
    } catch (e) {
      setError(toErrorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  const copyTag = async () => {
    if (!challenge) return;
    try {
      await navigator.clipboard.writeText(challenge.metaTag);
      setCopied(true);
      setTimeout(() => setCopied(false), 1500);
    } catch {
      /* clipboard unavailable — user can select manually */
    }
  };

  return (
    <Card>
      <div className="so-verify__head">
        <h3 className="so-card__title mb-0">Verify ownership — {website.name}</h3>
        <button type="button" className="so-btn so-btn--ghost so-btn--sm" onClick={onClose}>Close</button>
      </div>

      {loading && <p className="so-text-muted mb-0">Loading verification status…</p>}

      {!loading && verified && (
        <Alert variant="success">
          This website is verified{status?.verifiedAt ? ` (on ${new Date(status.verifiedAt).toLocaleDateString()})` : ''}.
        </Alert>
      )}

      {!loading && !verified && (
        <>
          <p className="so-text-muted">
            Prove you own <strong>{website.url}</strong> by adding a meta tag to your site's home page
            <code> &lt;head&gt;</code>, then click Verify.
          </p>

          {!challenge && (
            <Button variant="primary" onClick={getCode} disabled={busy}>
              {busy ? 'Generating…' : 'Get verification code'}
            </Button>
          )}

          {challenge && (
            <>
              <div className="so-verify__step">1. Add this tag to your site's <code>&lt;head&gt;</code>:</div>
              <div className="so-verify__code">
                <code>{challenge.metaTag}</code>
                <button type="button" className="so-btn so-btn--ghost so-btn--sm" onClick={copyTag}>
                  {copied ? 'Copied' : 'Copy'}
                </button>
              </div>
              <div className="so-text-muted so-small">
                Expires {new Date(challenge.expiresAt).toLocaleString()}.
              </div>
              <div className="so-verify__step">2. Publish it, then:</div>
              <Button variant="primary" onClick={runVerify} disabled={busy}>
                {busy ? 'Checking…' : 'Verify now'}
              </Button>
            </>
          )}

          {status?.websiteVerificationStatus === 'Failed' && !error && (
            <Alert variant="error">
              We couldn't find the tag yet{status.attempts ? ` (attempt ${status.attempts})` : ''}. Publish it and retry.
            </Alert>
          )}
        </>
      )}

      {error && <Alert variant="error">{error}</Alert>}
    </Card>
  );
}
