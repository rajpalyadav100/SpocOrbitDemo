import { useState } from 'react';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { useAppSelector } from '../../app/hooks';
import { listCleanupHistory } from '../../api/auditRetentionApi';
import type { ArCleanupRun, ArHistoryParams } from '../../types/auditRetention';
import { useSelectedWebsite } from './hooks';
import { ONPAGE_PATH, formatDateTimeLong, formatNumber, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { Clip, MdTable } from './metadata/MdTable';
import { AuditMonitoringNav } from './auditMonitoring/Bits';
import { useUrlState } from './auditMonitoring/hooks';
import { auditCode } from './auditMonitoring/lib';
import { AdminOnly, StatusBadge, When } from './auditSchedule/Bits';
import { isAdminRole, retentionPath } from './auditSchedule/lib';

/**
 * FE-ON-013-F2.9: cleanup execution history (administrators only). The backend lists runs with paging only (no status, date or website filter)
 * and has no detail endpoint, so the detail panel shows the selected row.
 */
export function CleanupHistoryPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const { params, update } = useUrlState();
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const [open, setOpen] = useState<ArCleanupRun | null>(null);

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-rec so-am">
      <OnPageHeader
        websiteId={website?.id}
        title="Cleanup History"
        description="History of cleanup executions."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, website?.id) }, { label: 'Retention', to: retentionPath(website?.id) }, { label: 'Cleanup history' }]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <AuditMonitoringNav websiteId={website.id} />
            <div className="so-onpage__toolbar"><WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} /></div>
            {!isAdminRole(roles) ? <AdminOnly what="Cleanup history" /> : (
              <>
                <MdTable<ArCleanupRun, ArHistoryParams>
                  name="Cleanup history" noun="cleanups" scope={website.id} params={params} update={update} noSearch
                  searchLabel="" searchPlaceholder="" emptyTitle="No cleanup history" emptyText="Cleanup executions appear here once cleanup has run."
                  listFilters={{}}
                  filters={[]}
                  rowKey={(r) => r.id}
                  load={(p, signal) => listCleanupHistory(website.id, p, signal)}
                  columns={[
                    { header: 'Cleanup ID', cell: (r) => <span title={r.id}>{auditCode(r.id)}</span> },
                    { header: 'Scope', cell: (r) => (r.websiteId ? 'Website' : 'Organization') },
                    { header: 'Started At', cell: (r) => <When value={r.startedAt} /> },
                    { header: 'Completed At', cell: (r) => <When value={r.completedAt} /> },
                    { header: 'Records Processed', cell: (r) => formatNumber(r.pagesPurged + r.comparisonsDeleted + r.snapshotsArchived) },
                    { header: 'Status', cell: (r) => <StatusBadge value={r.status} /> },
                    { header: 'Error', cell: (r) => (r.error ? <Clip text={r.error} max={220} /> : <span className="so-am__na">—</span>) },
                    { header: 'Action', cell: (r) => <button type="button" className="btn so-btn" onClick={() => setOpen(r)} aria-label={`View details of cleanup ${auditCode(r.id)}`}>View Details</button> },
                  ]}
                />
                {open && (
                  <Card>
                    <div className="so-am__head">
                      <h3 className="so-card__title" id="cleanup-detail">Cleanup details</h3>
                      <Button onClick={() => setOpen(null)}>Close</Button>
                    </div>
                    {open.status === 'Failed' && <Alert variant="error">This cleanup failed{open.error ? `: ${open.error}` : '.'}</Alert>}
                    <dl className="so-am__facts">
                      <div><dt>Cleanup ID</dt><dd title={open.id}>{auditCode(open.id)}</dd></div>
                      <div><dt>Scope</dt><dd>{open.websiteId ? 'Website' : 'Organization'}</dd></div>
                      <div><dt>Status</dt><dd><StatusBadge value={open.status} /></dd></div>
                      <div><dt>Attempts</dt><dd>{open.attempts}</dd></div>
                      <div><dt>Started</dt><dd>{formatDateTimeLong(open.startedAt)}</dd></div>
                      <div><dt>Completed</dt><dd>{formatDateTimeLong(open.completedAt)}</dd></div>
                      <div><dt>Pages purged</dt><dd>{formatNumber(open.pagesPurged)}</dd></div>
                      <div><dt>Comparisons deleted</dt><dd>{formatNumber(open.comparisonsDeleted)}</dd></div>
                      <div><dt>Snapshots archived</dt><dd>{formatNumber(open.snapshotsArchived)}</dd></div>
                    </dl>
                    <p className="so-text-muted so-small mb-0">The retention values applied by a run are not recorded with it; see Retention settings for the current policy.</p>
                  </Card>
                )}
              </>
            )}
          </div>
        )}
      </WebsiteGate>
    </div>
  );
}
