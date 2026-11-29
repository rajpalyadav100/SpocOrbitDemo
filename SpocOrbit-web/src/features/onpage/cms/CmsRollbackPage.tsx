import { useEffect, useRef, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { getCmsChange, requestCmsRollback } from '../../../api/cmsApi';
import { newIdempotencyKey } from '../../../api/verificationApi';
import type { CmsChangeDetail, CmsRollbackResult } from '../../../types/cms';
import { formatDateTime } from '../lib';
import { CmsPage, CmsStatusBadge, Facts, NoPermission, type CmsCtx } from './Bits';
import { cmsErrorMessage, cmsResultsPath } from './lib';

// DG-ON-015 (FE-ON-015.11): rollback. Shown only when the backend reports it supported and permitted; a changed CMS value (conflict) disables it.

function Body({ websiteId, access }: CmsCtx) {
  const { changeId = '' } = useParams();
  const navigate = useNavigate();
  const [data, setData] = useState<CmsChangeDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [checked, setChecked] = useState(false);
  const [busy, setBusy] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);
  const [result, setResult] = useState<CmsRollbackResult | null>(null);
  const inFlight = useRef(false);
  const key = useRef(newIdempotencyKey());

  useEffect(() => {
    const ctrl = new AbortController();
    getCmsChange(websiteId, changeId, ctrl.signal).then(setData).catch((e) => { if (!ctrl.signal.aborted) setError(cmsErrorMessage(e, 'The rollback details could not be loaded.')); });
    return () => ctrl.abort();
  }, [websiteId, changeId]);

  const submit = async () => {
    if (inFlight.current) return;
    inFlight.current = true;
    setBusy(true);
    setSubmitError(null);
    try {
      setResult(await requestCmsRollback(websiteId, changeId, key.current));
    } catch (e) {
      setSubmitError(cmsErrorMessage(e, 'The rollback failed.'));
      inFlight.current = false;
    } finally {
      setBusy(false);
    }
  };

  if (error) return <Alert variant="error">{error}</Alert>;
  if (!data) return <div className="so-skeleton" role="status" aria-label="Loading rollback details" />;

  const r = data.rollback;
  const back = <Button type="button" onClick={() => navigate(cmsResultsPath(changeId, websiteId))}>Back to Results</Button>;

  if (!r || !r.supported) {
    return <Card><div className="so-empty"><div className="so-empty__title">Rollback is not available</div><div className="so-text-muted mb-2">This change cannot be rolled back through {data.providerName}.</div>{back}</div></Card>;
  }
  if (!r.permitted || !access.canRollback) return <Card><NoPermission what="request a rollback" />{back}</Card>;

  const done = result ?? r.result;
  const disabled = !checked || r.conflict || busy || !!done;

  return (
    <>
      {r.conflict && <Alert variant="error"><strong>Rollback disabled.</strong> {r.conflictReason ?? 'The CMS content was changed independently after this change was applied.'}</Alert>}
      <Card>
        <h2 className="so-card__title">Rollback eligibility</h2>
        <Facts items={[
          ['Original Application ID', data.id], ['Page URL', r.pageUrl], ['CMS Provider', data.providerName],
          ['Original Value', r.originalValue ?? '—'], ['Currently Applied Value', r.currentValue ?? '—'], ['Proposed Rollback Value', r.rollbackValue ?? '—'],
          ['Rollback Support', 'Supported'], ['Current Conflict Status', r.conflict ? 'Conflict detected' : 'No conflict'],
        ]} />
      </Card>

      {done ? (
        <Card>
          <h2 className="so-card__title">Rollback result</h2>
          <Facts items={[
            ['Rollback Status', <CmsStatusBadge key="s" status={done.status} />], ['CMS Response', done.cmsResponse ?? '—'],
            ['Rollback Timestamp', formatDateTime(done.rolledBackAt)], ['Restored Value', done.restoredValue ?? '—'], ['Failure Reason', done.failureReason ?? '—'],
          ]} />
          {back}
        </Card>
      ) : (
        <Card>
          <Alert variant="info">Confirming restores the previous value in your CMS. The live page content will change.</Alert>
          <label htmlFor="cms-rollback-confirm" className="so-cms__confirm">
            <input id="cms-rollback-confirm" type="checkbox" checked={checked} disabled={busy} onChange={(e) => setChecked(e.target.checked)} />
            I understand the previous value will be restored in the CMS.
          </label>
          {submitError && <Alert variant="error">{submitError}</Alert>}
          <div className="so-cms__foot">
            <Button type="button" onClick={() => navigate(cmsResultsPath(changeId, websiteId))} disabled={busy}>Cancel</Button>
            <Button type="button" variant="danger" onClick={() => void submit()} disabled={disabled}>{busy ? 'Rolling back…' : 'Confirm Rollback'}</Button>
          </div>
        </Card>
      )}
    </>
  );
}

export function CmsRollbackPage() {
  return (
    <CmsPage title="Rollback Change" description="Restore a previously published value to its original." crumb="Rollback" noSelector>
      {(ctx) => <Body {...ctx} />}
    </CmsPage>
  );
}
