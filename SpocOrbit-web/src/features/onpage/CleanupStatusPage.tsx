import { Link } from 'react-router-dom';
import { Card } from '../../components/Card';
import { useAppSelector } from '../../app/hooks';
import { getCleanupStatus } from '../../api/auditRetentionApi';
import { useSelectedWebsite } from './hooks';
import { useRequest } from './pageFacts/hooks';
import { ONPAGE_PATH, formatNumber, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { AuditMonitoringNav, Kpi, RequestState } from './auditMonitoring/Bits';
import { AdminOnly, StatusBadge, When } from './auditSchedule/Bits';
import { cleanupHistoryPath, isAdminRole, retentionPath } from './auditSchedule/lib';

/** FE-ON-013-F2.8: cleanup monitoring (administrators only). Shows only what the backend returns; there is no manual cleanup control (the backend offers none). */
export function CleanupStatusPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const admin = isAdminRole(roles);
  const req = useRequest(websiteId && admin ? `${websiteId}|ar-cleanup` : null, (signal) => getCleanupStatus(websiteId!, signal));
  const c = req.data;
  const run = c?.lastRun ?? null;
  const eligible = c ? c.eligiblePages + c.eligibleComparisons + c.eligibleSnapshots : 0;

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-rec so-am">
      <OnPageHeader
        websiteId={websiteId}
        title="Cleanup Status"
        description="Monitor audit retention cleanup."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Retention', to: retentionPath(websiteId) }, { label: 'Cleanup status' }]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <AuditMonitoringNav websiteId={website.id} />
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              <div className="so-onpage__actions">
                <Link to={retentionPath(website.id)} className="btn so-btn so-onpage__btn">Retention Settings</Link>
                <Link to={cleanupHistoryPath(website.id)} className="btn so-btn so-onpage__btn">Cleanup History</Link>
              </div>
            </div>
            {!admin ? <AdminOnly what="Cleanup status" /> : (
              <RequestState loading={req.loading && !c} error={req.error} onRetry={() => req.reload()}>
                {c && (
                  <>
                    <Card>
                      <dl className="so-am__facts">
                        <div><dt>Cleanup</dt><dd><StatusBadge value={c.autoCleanupEnabled ? 'Enabled' : 'Disabled'} /></dd></div>
                        <div><dt>Last cleanup</dt><dd><When value={run?.startedAt} /></dd></div>
                        <div><dt>Next cleanup</dt><dd>{c.autoCleanupEnabled ? <When value={c.nextRunAt} /> : <span className="so-am__na">Not scheduled</span>}</dd></div>
                        <div><dt>Last execution status</dt><dd>{run ? <StatusBadge value={run.status} /> : <span className="so-am__na">No cleanup yet</span>}</dd></div>
                        <div><dt>Cleanup result</dt><dd>{run ? (run.error ?? `${formatNumber(run.pagesPurged)} pages purged, ${formatNumber(run.comparisonsDeleted)} comparisons deleted, ${formatNumber(run.snapshotsArchived)} snapshots archived`) : <span className="so-am__na">—</span>}</dd></div>
                      </dl>
                      {eligible === 0 && <p className="so-text-muted so-small mt-2 mb-0">No records are currently eligible for cleanup.</p>}
                    </Card>
                    <div className="so-am__metrics" role="group" aria-label="Eligible for cleanup">
                      <Kpi label="Eligible Pages" value={formatNumber(c.eligiblePages)} />
                      <Kpi label="Eligible Comparisons" value={formatNumber(c.eligibleComparisons)} />
                      <Kpi label="Eligible Snapshots" value={formatNumber(c.eligibleSnapshots)} />
                    </div>
                    {run && (
                      <div className="so-am__metrics" role="group" aria-label="Last cleanup result">
                        <Kpi label="Pages Purged" value={formatNumber(run.pagesPurged)} />
                        <Kpi label="Comparisons Deleted" value={formatNumber(run.comparisonsDeleted)} />
                        <Kpi label="Snapshots Archived" value={formatNumber(run.snapshotsArchived)} />
                      </div>
                    )}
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
