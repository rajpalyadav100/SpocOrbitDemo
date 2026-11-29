import { Link, useParams, useSearchParams } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Card } from '../../components/Card';
import { ArrowLeft } from '../../components/icons';
import { useAppSelector } from '../../app/hooks';
import { getIssueHistory, updateIssueReviewStatus } from '../../api/auditMonitoringApi';
import type { AmReviewStatus } from '../../types/auditMonitoring';
import { isGuid } from '../problems/lib/problemSearch';
import { useSelectedWebsite } from './hooks';
import { useRequest } from './pageFacts/hooks';
import { ONPAGE_PATH, formatDateTimeLong, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { canChangeStatus } from './linksImages/lib';
import { AuditMonitoringNav, LifecycleBadge, RequestState } from './auditMonitoring/Bits';
import { LifecycleTimeline } from './auditMonitoring/LifecycleTimeline';
import { ReviewStatusForm } from './auditMonitoring/ReviewStatusForm';
import { auditCode, lifecyclePath, REVIEW_STATUSES, reviewStatusLabel, snapshotPath } from './auditMonitoring/lib';

/**
 * FE-ON-013-F1.7: Individual issue lifecycle detail. The repo has no generic SEO issue detail page (only per-category ones), so this one route
 * serves the lifecycle table and the snapshot Issues tab. `?snapshotId=` keeps the snapshot the user came from. The backend returns the
 * transition events only, so the facts above the timeline come from the latest event (there is no issue title or severity in this contract).
 */
export function IssueLifecycleDetailPage() {
  const { issueId } = useParams();
  const [params] = useSearchParams();
  const { websites, status, error: websitesError, website, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const valid = isGuid(issueId);
  const snapshotId = isGuid(params.get('snapshotId')) ? params.get('snapshotId')! : undefined;

  const history = useRequest(websiteId && valid ? `${websiteId}|${issueId}` : null, (signal) => getIssueHistory(websiteId!, issueId!, signal));
  // Oldest first, so the timeline reads in the order things happened.
  const events = [...(history.data ?? [])].sort((a, b) => a.createdAt.localeCompare(b.createdAt));
  const latest = events[events.length - 1];
  const canEdit = canChangeStatus(roles ?? []);

  const save = async (reviewStatus: AmReviewStatus) => {
    await updateIssueReviewStatus(websiteId!, issueId!, reviewStatus);
    history.reload(); // the timeline and statuses are re-read from the backend, not patched locally
  };

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-am">
      <OnPageHeader
        websiteId={websiteId}
        title={latest ? latest.ruleCode : 'Issue lifecycle'}
        description="Lifecycle history and review status of this issue."
        crumbs={[
          { label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Issue Lifecycle', to: lifecyclePath(websiteId) }, { label: latest?.ruleCode ?? 'Issue' },
        ]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <AuditMonitoringNav websiteId={website.id} />
            <div className="so-am__links">
              <Link to={lifecyclePath(website.id)} className="so-am__back"><ArrowLeft size={14} /> Back to Issue Lifecycle</Link>
              {snapshotId && <Link to={snapshotPath(snapshotId, website.id, 'issues')} className="so-am__back">Back to snapshot {auditCode(snapshotId)}</Link>}
            </div>
            {!valid ? (
              <Alert variant="error">This issue link is not valid. Open an issue from Issue Lifecycle.</Alert>
            ) : (
              <RequestState loading={history.loading && !history.data} error={history.error} onRetry={() => history.reload()}>
                {history.data && !latest && (
                  <Card><div className="so-empty"><div className="so-empty__title">No lifecycle history</div><div className="so-text-muted">No events were found for this issue.</div></div></Card>
                )}
                {latest && (
                  <>
                    <Card>
                      <dl className="so-am__facts">
                        <div><dt>Rule code</dt><dd>{latest.ruleCode}</dd></div>
                        <div><dt>Website</dt><dd>{website.name}</dd></div>
                        <div><dt>Page URL</dt><dd className="text-break">{latest.pageUrl ?? '—'}</dd></div>
                        <div><dt>First detected</dt><dd>{formatDateTimeLong(latest.firstDetectedAt)}</dd></div>
                        <div><dt>Last detected</dt><dd>{formatDateTimeLong(latest.lastDetectedAt)}</dd></div>
                        <div><dt>Lifecycle classification (automatic)</dt><dd><LifecycleBadge value={latest.newClassification} /></dd></div>
                        <div><dt>Review status (yours)</dt><dd>{reviewStatusLabel(latest.newReviewStatus)}</dd></div>
                      </dl>
                    </Card>
                    <Card>
                      <h3 className="so-card__title">Update review status</h3>
                      <ReviewStatusForm key={latest.newReviewStatus} current={latest.newReviewStatus} allowed={REVIEW_STATUSES} canEdit={canEdit} onSave={save} />
                    </Card>
                    <Card>
                      <h3 className="so-card__title" id="timeline">Lifecycle timeline</h3>
                      <LifecycleTimeline events={events} />
                    </Card>
                  </>
                )}
              </RequestState>
            )}
          </div>
        )}
      </WebsiteGate>
    </div>
  );
}
