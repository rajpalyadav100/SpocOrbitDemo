import { useEffect, useRef, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { applyCmsChanges, approveCmsChanges, getCmsPreview, validateCmsChanges } from '../../../api/cmsApi';
import { newIdempotencyKey } from '../../../api/verificationApi';
import type { CmsPreview, CmsValidation } from '../../../types/cms';
import { CmsPage, CmsStatusBadge, Facts, NoPermission, type CmsCtx } from './Bits';
import { cmsErrorMessage, cmsPreviewPath, cmsProgressPath, cmsRecommendationsPath, humanize, previewBlockReason } from './lib';

// DG-ON-015 (FE-ON-015.7): explicit approval. Approval references the exact preview version, is blocked by a stale/conflicting preview or failed
// validation, and cannot be submitted twice. Approve and apply are separate calls but both only run from this one user action; if apply fails after
// a successful approve, a retry only repeats apply.

function Body({ websiteId, websiteName, access }: CmsCtx) {
  const { changeId = '' } = useParams();
  const navigate = useNavigate();
  const [preview, setPreview] = useState<CmsPreview | null>(null);
  const [validation, setValidation] = useState<CmsValidation | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [checked, setChecked] = useState(false);
  const [busy, setBusy] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);
  const inFlight = useRef(false);
  const approved = useRef(false);
  const approveKey = useRef(newIdempotencyKey());
  const applyKey = useRef(newIdempotencyKey());

  useEffect(() => {
    const ctrl = new AbortController();
    (async () => {
      try {
        const p = await getCmsPreview(websiteId, changeId, ctrl.signal);
        if (ctrl.signal.aborted) return;
        setPreview(p);
        const v = await validateCmsChanges(websiteId, { changeId: p.changeId, previewVersion: p.version });
        if (!ctrl.signal.aborted) setValidation(v);
      } catch (e) {
        if (!ctrl.signal.aborted) setError(cmsErrorMessage(e, 'The approval details could not be loaded.'));
      }
    })();
    return () => ctrl.abort();
  }, [websiteId, changeId]);

  const approve = async () => {
    if (!preview || inFlight.current) return;
    inFlight.current = true;
    setBusy(true);
    setSubmitError(null);
    try {
      if (!approved.current) {
        await approveCmsChanges(websiteId, { changeId: preview.changeId, previewVersion: preview.version, confirmed: true }, approveKey.current);
        approved.current = true;
      }
      await applyCmsChanges(websiteId, { changeId: preview.changeId }, applyKey.current);
      navigate(cmsProgressPath(preview.changeId, websiteId));
    } catch (e) {
      setSubmitError(cmsErrorMessage(e));
      inFlight.current = false;
      setBusy(false);
    }
  };

  if (error) return <Alert variant="error">{error}</Alert>;
  if (!preview || !validation) return <div className="so-skeleton" role="status" aria-label="Loading approval details" />;

  const block = previewBlockReason(preview);
  const canAct = access.canApprove && access.canPublish;
  const disabled = !checked || !!block || !validation.valid || validation.conflict || busy || !canAct;
  const pages = Array.from(new Set(preview.items.map((i) => i.pageUrl)));
  const types = Array.from(new Set(preview.items.map((i) => humanize(i.recommendationType))));

  return (
    <>
      {!canAct && <NoPermission what="approve and publish changes" />}
      {block && <Alert variant="error"><strong>Approval disabled.</strong> {block}</Alert>}
      {!block && (!validation.valid || validation.conflict) && <Alert variant="error"><strong>Approval disabled.</strong> Validation failed. Go back to the preview and fix or refresh it.</Alert>}

      <Card>
        <h2 className="so-card__title">Approval Summary</h2>
        <Facts
          items={[
            ['Website', websiteName],
            ['CMS Provider', preview.providerName],
            ['Selected Page', pages.join(', ')],
            ['Number of Changes', String(preview.items.length)],
            ['Recommendation Types', types.join(', ')],
            ['Preview Version', preview.version],
          ]}
        />
        <p>You are about to publish {preview.items.length} change{preview.items.length === 1 ? '' : 's'} to your live {preview.providerName} website.</p>
      </Card>

      <Card>
        <h2 className="so-card__title">Change Review</h2>
        <div className="so-table-scroll">
          <table className="so-table" aria-label="Changes to approve">
            <thead>
              <tr><th scope="col">Page URL</th><th scope="col">Field</th><th scope="col">Current Value</th><th scope="col">Approved Proposed Value</th><th scope="col">Validation</th></tr>
            </thead>
            <tbody>
              {preview.items.map((i) => (
                <tr key={`${i.recommendationId}-${i.fieldName}`}>
                  <td>{i.pageUrl}</td><td>{humanize(i.fieldName)}</td><td>{i.before ?? '—'}</td><td>{i.proposed ?? '—'}</td>
                  <td><CmsStatusBadge status={i.validation} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Card>

      <Card>
        <label htmlFor="cms-confirm" className="so-cms__confirm">
          <input id="cms-confirm" type="checkbox" checked={checked} disabled={busy} onChange={(e) => setChecked(e.target.checked)} />
          I have reviewed the before-and-after changes and authorize applying these changes to the selected CMS website.
        </label>
        {submitError && <Alert variant="error">{submitError}</Alert>}
        <div className="so-cms__foot">
          <Button type="button" onClick={() => navigate(cmsRecommendationsPath(websiteId, preview.connectionId))} disabled={busy}>Cancel</Button>
          <Button type="button" onClick={() => navigate(cmsPreviewPath(preview.changeId, websiteId))} disabled={busy}>Back to Preview</Button>
          <Button type="button" variant="primary" onClick={() => void approve()} disabled={disabled}>{busy ? 'Approving…' : 'Approve Changes'}</Button>
        </div>
      </Card>
    </>
  );
}

export function CmsApprovalPage() {
  return (
    <CmsPage title="Confirm Publish to CMS" description="Explicit approval is required before anything is published." crumb="Approval" noSelector>
      {(ctx) => <Body {...ctx} />}
    </CmsPage>
  );
}
