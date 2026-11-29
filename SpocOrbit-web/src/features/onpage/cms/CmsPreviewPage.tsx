import { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { createCmsPreview, getCmsPreview, validateCmsChanges } from '../../../api/cmsApi';
import { newIdempotencyKey } from '../../../api/verificationApi';
import type { CmsPreview, CmsValidation } from '../../../types/cms';
import { formatDateTime } from '../lib';
import { CmsPage, Facts, type CmsCtx } from './Bits';
import { DiffPanel, PreviewDetailsTable, ValidationPanel } from './PreviewParts';
import { cmsApprovalPath, cmsErrorMessage, cmsPreviewPath, cmsRecommendationsPath, humanize, previewBlockReason } from './lib';

// DG-ON-015 (FE-ON-015.5 / .6): mandatory before/after preview and validation. A stale, expired or conflicting preview blocks the
// way to approval; nothing is published or updated from here. The route id is the change id the backend returns when it creates a preview.

function Body({ websiteId, websiteName }: CmsCtx) {
  const { previewId = '' } = useParams();
  const navigate = useNavigate();
  const [preview, setPreview] = useState<CmsPreview | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [nonce, setNonce] = useState(0);
  const [validation, setValidation] = useState<CmsValidation | null>(null);
  const [validating, setValidating] = useState(false);
  const [refreshing, setRefreshing] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);

  useEffect(() => {
    const ctrl = new AbortController();
    setPreview(null);
    setError(null);
    setValidation(null);
    getCmsPreview(websiteId, previewId, ctrl.signal).then(setPreview).catch((e) => { if (!ctrl.signal.aborted) setError(cmsErrorMessage(e, 'The preview could not be loaded.')); });
    return () => ctrl.abort();
  }, [websiteId, previewId, nonce]);

  const block = preview ? previewBlockReason(preview) : null;

  const validate = async () => {
    if (!preview || validating) return;
    setValidating(true);
    setActionError(null);
    try {
      setValidation(await validateCmsChanges(websiteId, { changeId: preview.changeId, previewVersion: preview.version }));
    } catch (e) {
      setActionError(cmsErrorMessage(e, 'Validation failed.'));
    } finally {
      setValidating(false);
    }
  };

  const refresh = async () => {
    if (!preview || refreshing) return;
    setRefreshing(true);
    setActionError(null);
    try {
      const p = await createCmsPreview({ websiteId: preview.websiteId, connectionId: preview.connectionId, recommendationIds: preview.items.map((i) => i.recommendationId) }, newIdempotencyKey());
      if (p.changeId === previewId) setNonce((n) => n + 1);
      else navigate(cmsPreviewPath(p.changeId, websiteId), { replace: true });
    } catch (e) {
      setActionError(cmsErrorMessage(e, 'The preview could not be refreshed.'));
    } finally {
      setRefreshing(false);
    }
  };

  if (error) return <Alert variant="error">{error} <Button type="button" onClick={() => setNonce((n) => n + 1)}>Retry</Button></Alert>;
  if (!preview) return <div className="so-skeleton" role="status" aria-label="Loading preview" />;

  const pages = Array.from(new Set(preview.items.map((i) => i.pageUrl)));
  const canContinue = !block && !!validation?.valid && !validation.conflict;

  return (
    <>
      <Card>
        <Facts
          items={[
            ['Preview ID', preview.previewId],
            ['CMS Provider', preview.providerName],
            ['Website', websiteName],
            ['Page URL', pages.join(', ')],
            ['Recommendations', String(preview.items.length)],
            ['Preview Generated At', formatDateTime(preview.generatedAt)],
            ['Preview Valid Until', preview.validUntil ? formatDateTime(preview.validUntil) : '—'],
          ]}
        />
      </Card>

      {block && (
        <Alert variant="error">
          <strong>{preview.conflict ? 'Conflict Detected' : 'Preview not current'}</strong> — {block} Approval is disabled.
        </Alert>
      )}
      {actionError && <Alert variant="error">{actionError}</Alert>}

      {preview.items.map((i) => <DiffPanel key={`${i.recommendationId}-${i.fieldName}`} item={i} />)}
      <Card>
        <h2 className="so-card__title">Preview Details</h2>
        <PreviewDetailsTable items={preview.items} />
        <p className="so-text-muted">Types: {Array.from(new Set(preview.items.map((i) => humanize(i.recommendationType)))).join(', ')}</p>
      </Card>

      {validating && <div role="status">Validating changes…</div>}
      {validation && <ValidationPanel result={validation} />}
      {!validation && !block && <p className="so-text-muted">Validate the changes before continuing to approval.</p>}

      <div className="so-cms__foot" role="group" aria-label="Preview actions">
        <Button type="button" onClick={() => navigate(cmsRecommendationsPath(websiteId, preview.connectionId))}>Back to Recommendations</Button>
        <Button type="button" onClick={() => void refresh()} disabled={refreshing}>{refreshing ? 'Refreshing…' : 'Refresh Preview'}</Button>
        <Button type="button" onClick={() => void validate()} disabled={validating || !!block}>{validating ? 'Validating…' : 'Validate Changes'}</Button>
        <Button type="button" variant="primary" onClick={() => navigate(cmsApprovalPath(preview.changeId, websiteId))} disabled={!canContinue}>Continue to Approval</Button>
      </div>
    </>
  );
}

export function CmsPreviewPage() {
  return (
    <CmsPage title="Preview Changes" description="Review the exact changes before publishing to your CMS." crumb="Preview & Diff" noSelector>
      {(ctx) => <Body {...ctx} />}
    </CmsPage>
  );
}
