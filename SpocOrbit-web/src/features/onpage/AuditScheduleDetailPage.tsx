import { Link, useParams } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Card } from '../../components/Card';
import { ArrowLeft } from '../../components/icons';
import { useAppSelector } from '../../app/hooks';
import { getAuditSchedule, listScheduleExecutions } from '../../api/auditScheduleApi';
import type { AsExecution, AsExecutionParams } from '../../types/auditSchedule';
import { isGuid } from '../problems/lib/problemSearch';
import { useSelectedWebsite } from './hooks';
import { useRequest } from './pageFacts/hooks';
import { ONPAGE_PATH, formatDateTimeLong, formatNumber, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { canChangeStatus } from './linksImages/lib';
import { Clip, MdTable } from './metadata/MdTable';
import { AuditMonitoringNav, RequestState } from './auditMonitoring/Bits';
import { auditCode, snapshotPath } from './auditMonitoring/lib';
import { useUrlState } from './auditMonitoring/hooks';
import { Count, StatusBadge, ViewOnlyNote, When } from './auditSchedule/Bits';
import { frequencyText, scheduleSettingsPath, schedulesPath } from './auditSchedule/lib';

/**
 * FE-ON-013-F2.3 / F2.4: schedule detail with its execution history; next run, last run and the history come from the backend.
 * GAP-09: read-only. The schedule is changed on the On-Page SEO Settings page (PUT crawl-settings).
 */
export function AuditScheduleDetailPage() {
  const { scheduleId } = useParams();
  const { websites, status, error: websitesError, website, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const { params, update } = useUrlState();
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const valid = isGuid(scheduleId);

  const sched = useRequest(websiteId && valid ? `${websiteId}|${scheduleId}` : null, (signal) => getAuditSchedule(websiteId!, scheduleId!, signal));
    const s = sched.data;
  const manage = canChangeStatus(roles ?? []);
  const name = s ? s.name || 'Unnamed schedule' : '';

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-rec so-am">
      <OnPageHeader
        websiteId={websiteId}
        title={s ? name : 'Schedule Detail'}
        description="Schedule configuration, next run and execution history."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Schedule', to: schedulesPath(websiteId) }, { label: s ? name : 'Detail' }]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <AuditMonitoringNav websiteId={website.id} />
            <Link to={schedulesPath(website.id)} className="so-am__back"><ArrowLeft size={14} /> Back to Schedules</Link>
            {!valid ? (
              <Alert variant="error">This schedule link is not valid. Open a schedule from the list.</Alert>
            ) : (
              <RequestState loading={sched.loading && !s} error={sched.error} onRetry={() => sched.reload()}>
                {s && (
                  <>
                    {!manage && <ViewOnlyNote what="this schedule" />}
                    <Card>
                      <div className="so-am__head">
                        <h3 className="so-card__title mb-0">Schedule information</h3>
                        <span className="so-pf__actions">
                          {/* GAP-09: the schedule is changed (and enabled/disabled) on the On-Page SEO Settings page only. */}
                          {manage && <Link to={scheduleSettingsPath(website.id)} className="btn so-btn">Change in Settings</Link>}
                          <a href="#executions" className="btn so-btn">View Execution History</a>
                        </span>
                      </div>
                      <dl className="so-am__facts">
                        <div><dt>Schedule name</dt><dd>{name}</dd></div>
                        <div><dt>Website</dt><dd>{s.websiteName ?? website.name}</dd></div>
                        <div><dt>Frequency</dt><dd>{s.frequency}</dd></div>
                        <div><dt>Day and time</dt><dd>{frequencyText(s)}</dd></div>
                        <div><dt>Timezone</dt><dd>{s.timezone}</dd></div>
                        <div><dt>Audit scope</dt><dd>{s.pageScope === 'All' ? 'All pages' : `Selected pages (${s.selectedPages.length})`}</dd></div>
                        <div><dt>Status</dt><dd><StatusBadge value={s.enabled ? 'Enabled' : 'Disabled'} /></dd></div>
                        <div><dt>Created</dt><dd>{formatDateTimeLong(s.createdAt)}</dd></div>
                      </dl>
                    </Card>
                    <Card>
                      <h3 className="so-card__title">Schedule details</h3>
                      <dl className="so-am__facts">
                        <div><dt>Next run</dt><dd>{s.enabled ? <When value={s.nextRunAt} /> : <span className="so-am__na">Not scheduled</span>}</dd></div>
                        <div><dt>Last run</dt><dd><When value={s.lastRunAt} /></dd></div>
                        <div><dt>Last run status</dt><dd>{s.lastRunStatus ? <StatusBadge value={s.lastRunStatus} /> : <span className="so-am__na">No runs yet</span>}</dd></div>
                        <div><dt>Estimated pages</dt><dd><Count value={s.estimatedPages} /></dd></div>
                        <div><dt>Consecutive failures</dt><dd>{formatNumber(s.consecutiveFailures)}</dd></div>
                        <div><dt>Plan page limit</dt><dd>{s.planPageLimit == null ? 'No limit' : formatNumber(s.planPageLimit)}</dd></div>
                        {s.lastError && <div><dt>Last error</dt><dd>{s.lastError}</dd></div>}
                      </dl>
                    </Card>
                    <Card>
                      <h3 className="so-card__title" id="executions">Execution history</h3>
                      <MdTable<AsExecution, AsExecutionParams>
                        name="Schedule executions" noun="executions" scope={`${website.id}|${s.id}`} params={params} update={update} noSearch
                        searchLabel="" searchPlaceholder="" emptyTitle="No schedule executions" emptyText="This schedule has not run yet."
                        listFilters={{}}
                        filters={[]}
                        rowKey={(r) => r.jobId}
                        load={(p, signal) => listScheduleExecutions(website.id, s.id, p, signal)}
                        columns={[
                          { header: 'Execution (crawl job) ID', cell: (r) => <span title={r.jobId}>{auditCode(r.jobId)}</span> },
                          { header: 'Started At', cell: (r) => <When value={r.startedAt ?? r.requestedAt} /> },
                          { header: 'Completed At', cell: (r) => <When value={r.completedAt} /> },
                          { header: 'Pages Fetched', cell: (r) => formatNumber(r.pagesCrawled) } /* FE-CRAWL-LIMIT-001: per run */,
                          { header: 'Status', cell: (r) => <StatusBadge value={r.status} /> },
                          { header: 'Failure Reason', cell: (r) => (r.error ? <Clip text={r.error} max={260} /> : <span className="so-am__na">—</span>) },
                          { header: 'Action', cell: (r) => (r.snapshotId ? <Link to={snapshotPath(r.snapshotId, website.id)} aria-label={`View audit snapshot for execution ${auditCode(r.jobId)}`}>View Snapshot</Link> : <span className="so-am__na">No snapshot</span>) },
                        ]}
                      />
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
