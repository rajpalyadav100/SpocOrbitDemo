import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Dialog } from '../../../components/Dialog';
import { StatCard } from '../../../components/StatCard';
import { getCmsChange } from '../../../api/cmsApi';
import type { CmsChangeDetail, CmsChangeItem } from '../../../types/cms';
import { formatDateTime, pagePath } from '../lib';
import { CmsPage, CmsStatusBadge, Facts, type CmsCtx } from './Bits';
import { cmsAuditPath, cmsErrorMessage, cmsRollbackPath, humanize } from './lib';

// DG-ON-015 (FE-ON-015.9): publishing results. Counts are derived from the returned items only. A failed or conflicting item is never shown
// as applied: its status badge, failure reason and next action come straight from the backend.

function Body({ websiteId, access }: CmsCtx) {
  const { changeId = '' } = useParams();
  const [data, setData] = useState<CmsChangeDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [nonce, setNonce] = useState(0);
  const [open, setOpen] = useState<CmsChangeItem | null>(null);

  useEffect(() => {
    const ctrl = new AbortController();
    setData(null);
    setError(null);
    getCmsChange(websiteId, changeId, ctrl.signal).then(setData).catch((e) => { if (!ctrl.signal.aborted) setError(cmsErrorMessage(e, 'The results could not be loaded.')); });
    return () => ctrl.abort();
  }, [websiteId, changeId, nonce]);

  if (error) return <Alert variant="error">{error} <Button type="button" onClick={() => setNonce((x) => x + 1)}>Retry</Button></Alert>;
  if (!data) return <div className="so-skeleton" role="status" aria-label="Loading results" />;

  const count = (s: CmsChangeItem['status']) => data.items.filter((i) => i.status === s).length;
  const applied = count('Applied');
  const failed = count('Failed');
  const conflicts = count('Conflict');
  const failures = data.items.filter((i) => i.status === 'Failed' || i.status === 'Conflict');
  const canRollback = !!data.rollback?.supported && access.canRollback;

  return (
    <>
      {data.status === 'PartiallyApplied' && <Alert variant="error"><strong>Partially applied.</strong> {applied} of {data.items.length} changes were applied. The rest were not.</Alert>}
      {data.status === 'Failed' && <Alert variant="error"><strong>Publishing failed.</strong> No changes were applied.</Alert>}
      {data.status === 'Applied' && <Alert variant="success">All changes were applied to {data.providerName}.</Alert>}

      <div className="so-am__metrics so-am__metrics--5">
        <StatCard label="Total Changes" value={data.items.length} />
        <StatCard label="Successfully Applied" value={applied} />
        <StatCard label="Failed" value={failed} />
        <StatCard label="Partially Applied" value={data.status === 'PartiallyApplied' ? applied : 0} />
        <StatCard label="Conflicts" value={conflicts} />
      </div>

      <Card>
        <h2 className="so-card__title">Results</h2>
        <div className="so-table-scroll">
          <table className="so-table" aria-label="Publishing results">
            <thead>
              <tr>
                <th scope="col">Page URL</th><th scope="col">Field Name</th><th scope="col">Recommendation</th><th scope="col">Previous Value</th>
                <th scope="col">Applied Value</th><th scope="col">Status</th><th scope="col">CMS Response</th><th scope="col">Applied At</th><th scope="col">Actions</th>
              </tr>
            </thead>
            <tbody>
              {data.items.map((i) => (
                <tr key={i.id}>
                  <td title={i.pageUrl}>{pagePath(i.pageUrl)}</td><td>{humanize(i.fieldName)}</td><td>{i.recommendationTitle}</td>
                  <td>{i.previousValue ?? '—'}</td><td>{i.status === 'Applied' ? i.appliedValue ?? '—' : '—'}</td>
                  <td><CmsStatusBadge status={i.status} /></td><td>{i.cmsResponse ?? '—'}</td><td>{formatDateTime(i.appliedAt)}</td>
                  <td><Button type="button" onClick={() => setOpen(i)} aria-label={`View details of ${i.fieldName} on ${pagePath(i.pageUrl)}`}>Details</Button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Card>

      {failures.length > 0 && (
        <Card>
          <h2 className="so-card__title">Failure Details</h2>
          <ul className="so-cms__checks">
            {failures.map((i) => (
              <li key={i.id}>
                <CmsStatusBadge status={i.status} /> <strong>{humanize(i.fieldName)}</strong> on {pagePath(i.pageUrl)}
                <Facts items={[
                  ['Failure Reason', i.failureReason ?? '—'],
                  ['CMS Error Message', i.cmsResponse ?? '—'],
                  ['Failed Field', i.failedField ?? humanize(i.fieldName)],
                  ['Retry Available', i.retryAvailable ? 'Yes' : 'No'],
                  ['Recommended Next Action', i.nextAction ?? '—'],
                ]} />
              </li>
            ))}
          </ul>
        </Card>
      )}

      <div className="so-cms__foot" role="group" aria-label="Result actions">
        {access.canViewAudit && <Link to={cmsAuditPath(websiteId, data.id)} className="btn so-btn">View Audit History</Link>}
        {canRollback && <Link to={cmsRollbackPath(data.id, websiteId)} className="btn so-btn so-btn-danger">Request Rollback</Link>}
      </div>

      {open && (
        <Dialog title="Change details" onClose={() => setOpen(null)}>
          <Facts items={[
            ['Page URL', open.pageUrl], ['Field', humanize(open.fieldName)], ['Recommendation', open.recommendationTitle],
            ['Status', <CmsStatusBadge key="s" status={open.status} />], ['Previous Value', open.previousValue ?? '—'],
            ['Applied Value', open.status === 'Applied' ? open.appliedValue ?? '—' : '—'], ['CMS Response', open.cmsResponse ?? '—'],
          ]} />
          <div className="so-dialog__foot"><Button type="button" onClick={() => setOpen(null)}>Close</Button></div>
        </Dialog>
      )}
    </>
  );
}

export function CmsResultsPage() {
  return (
    <CmsPage title="Publishing Results" description="What was and was not applied to your CMS." crumb="Publishing Results" noSelector>
      {(ctx) => <Body {...ctx} />}
    </CmsPage>
  );
}
