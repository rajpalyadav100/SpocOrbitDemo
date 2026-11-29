import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { ProgressBar } from '../../../components/ProgressBar';
import { getCmsStatus } from '../../../api/cmsApi';
import type { CmsPublishStatus } from '../../../types/cms';
import { formatDateTime, pagePath } from '../lib';
import { CmsPage, CmsStatusBadge, Facts, type CmsCtx } from './Bits';
import { cmsAuditPath, cmsErrorMessage, cmsResultsPath, humanize, isTerminal } from './lib';

// DG-ON-015 (FE-ON-015.8): publishing progress. Polls every 4 s until the backend reports a terminal status. Counts and the percentage are
// shown only when the backend sends them; there is no automatic retry or publish action.

const POLL_MS = 4000;
const n = (v: number | null) => (v === null ? '—' : v);

function Body({ websiteId, websiteName, access }: CmsCtx) {
  const { changeId = '' } = useParams();
  const [status, setStatus] = useState<CmsPublishStatus | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [nonce, setNonce] = useState(0);

  useEffect(() => {
    let stop = false;
    let timer: ReturnType<typeof setTimeout> | undefined;
    const tick = async () => {
      try {
        const s = await getCmsStatus(websiteId, changeId);
        if (stop) return;
        setStatus(s);
        setError(null);
        if (!isTerminal(s.status)) timer = setTimeout(() => void tick(), POLL_MS);
      } catch (e) {
        if (!stop) setError(cmsErrorMessage(e, 'The publishing status could not be loaded.'));
      }
    };
    void tick();
    return () => { stop = true; if (timer) clearTimeout(timer); };
  }, [websiteId, changeId, nonce]);

  return (
    <>
      {error && <Alert variant="error">{error}</Alert>}
      {!status && !error && <div className="so-skeleton" role="status" aria-label="Loading publishing status" />}
      {status && (
        <>
          <Card>
            <h2 className="so-card__title">Applying Changes to CMS</h2>
            <Facts
              items={[
                ['Application ID', status.changeId],
                ['CMS Provider', status.providerName],
                ['Website', websiteName],
                ['Approved By', status.approvedBy ?? '—'],
                ['Approved At', formatDateTime(status.approvedAt)],
                ['Selected Changes', String(status.items.length)],
              ]}
            />
          </Card>
          <Card>
            <div role="status" aria-live="polite">
              <CmsStatusBadge status={status.status} />{' '}
              {!isTerminal(status.status) && <span className="so-text-muted">Checking again every few seconds…</span>}
            </div>
            {status.percent !== null && <ProgressBar label="Publishing progress" percent={status.percent} valueText={`${Math.round(status.percent)} percent`} />}
            <Facts
              items={[
                ['Progress', status.percent === null ? '—' : `${Math.round(status.percent)}%`],
                ['Total Changes', n(status.total)],
                ['Completed', n(status.completed)],
                ['Failed', n(status.failed)],
                ['Remaining', n(status.remaining)],
                ['Last Updated', formatDateTime(status.updatedAt)],
              ]}
            />
          </Card>
          <Card>
            <h2 className="so-card__title">Individual Change Status</h2>
            <div className="so-table-scroll">
              <table className="so-table" aria-label="Individual change status">
                <thead>
                  <tr><th scope="col">Page URL</th><th scope="col">Field</th><th scope="col">Recommendation</th><th scope="col">Application Status</th><th scope="col">CMS Response</th><th scope="col">Updated At</th></tr>
                </thead>
                <tbody>
                  {status.items.map((i) => (
                    <tr key={i.id}>
                      <td title={i.pageUrl}>{pagePath(i.pageUrl)}</td><td>{humanize(i.fieldName)}</td><td>{i.recommendationTitle}</td>
                      <td><CmsStatusBadge status={i.status} /></td><td>{i.cmsResponse ?? '—'}</td><td>{formatDateTime(i.updatedAt)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </Card>
        </>
      )}
      <div className="so-cms__foot" role="group" aria-label="Progress actions">
        <Button type="button" onClick={() => setNonce((x) => x + 1)}>Refresh Status</Button>
        <Link to={cmsResultsPath(changeId, websiteId)} className="btn so-btn so-btn-primary">View Results</Link>
        {access.canViewAudit && <Link to={cmsAuditPath(websiteId, changeId)} className="btn so-btn">View Audit Log</Link>}
      </div>
    </>
  );
}

export function CmsProgressPage() {
  return (
    <CmsPage title="Publishing Progress" description="Your approved changes are being applied to your CMS." crumb="Publishing Progress" noSelector>
      {(ctx) => <Body {...ctx} />}
    </CmsPage>
  );
}
