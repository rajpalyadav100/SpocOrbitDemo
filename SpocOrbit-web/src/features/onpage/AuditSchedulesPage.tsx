import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '../../components/Button';
import { Eye, RefreshCw } from '../../components/icons';
import { useAppSelector } from '../../app/hooks';
import { listAuditSchedules } from '../../api/auditScheduleApi';
import type { AsListParams, AuditSchedule } from '../../types/auditSchedule';
import { useSelectedWebsite } from './hooks';
import { ONPAGE_PATH, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { canChangeStatus } from './linksImages/lib';
import { MdTable } from './metadata/MdTable';
import { useRequest } from './pageFacts/hooks';
import { AuditMonitoringNav } from './auditMonitoring/Bits';
import { useUrlState } from './auditMonitoring/hooks';
import { oneOf } from './auditMonitoring/lib';
import { StatusBadge, When } from './auditSchedule/Bits';
import { SCHEDULE_STATUSES, frequencyText, scheduleDetailPath, scheduleSettingsPath } from './auditSchedule/lib';

/**
 * FE-ON-013-F2.1: the website's audit schedule (the backend allows one per website, so Create is offered only while there is none).
 * Website, status filter and paging live in the URL. The list is re-read from the backend on Refresh (`version`).
 * GAP-09: read-only monitoring view. Create, edit, enable and disable happen on the On-Page SEO Settings page (PUT crawl-settings).
 * The backend lists, filters and pages by status only: no name, frequency or last-status filter and no sorting.
 */
export function AuditSchedulesPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const { params, update } = useUrlState();
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const [version, setVersion] = useState(0);
  const existing = useRequest(websiteId ? `${websiteId}|as-count|${version}` : null, (signal) => listAuditSchedules(websiteId!, { pageNumber: 1, pageSize: 1 }, signal));
  const canWrite = canChangeStatus(roles ?? []);

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-rec so-am">
      <OnPageHeader
        websiteId={websiteId}
        title="Audit Schedules"
        description="Automate recurring website audits and monitoring."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Schedule' }]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <AuditMonitoringNav websiteId={website.id} />
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={() => update({ status: undefined, page: undefined })}>Clear all filters</Button>
                <Button className="so-onpage__btn" onClick={() => setVersion((v) => v + 1)}><RefreshCw size={16} />Refresh</Button>
                {canWrite && existing.data?.totalCount === 0 && <Link to={scheduleSettingsPath(website.id)} className="btn so-btn so-btn-primary so-onpage__btn">Create Schedule</Link>}
              </div>
            </div>
            <MdTable<AuditSchedule, AsListParams>
              name="Audit schedules" noun="schedules" scope={`${website.id}|${version}`} params={params} update={update} noSearch
              searchLabel="" searchPlaceholder="" emptyTitle="No schedules configured" emptyText="Create a schedule to run audits automatically."
              listFilters={{ status: oneOf(params.get('status'), SCHEDULE_STATUSES) }}
              filters={[{ param: 'status', label: 'Schedule status', options: SCHEDULE_STATUSES.map((s) => ({ value: s, label: s })) }]}
              rowKey={(r) => r.id}
              load={(p, signal) => listAuditSchedules(website.id, p, signal)}
              columns={[
                { header: 'Schedule Name', cell: (r) => <Link to={scheduleDetailPath(r.id, website.id)}>{r.name || 'Unnamed schedule'}</Link> },
                { header: 'Website', cell: (r) => r.websiteName ?? website.name },
                { header: 'Frequency', cell: (r) => frequencyText(r) },
                { header: 'Timezone', cell: (r) => r.timezone },
                { header: 'Next Run', cell: (r) => (r.enabled ? <When value={r.nextRunAt} /> : <span className="so-am__na">Not scheduled</span>) },
                { header: 'Last Run', cell: (r) => <When value={r.lastRunAt} /> },
                { header: 'Last Status', cell: (r) => (r.lastRunStatus ? <StatusBadge value={r.lastRunStatus} /> : <span className="so-am__na">No runs yet</span>) },
                { header: 'Status', cell: (r) => <StatusBadge value={r.enabled ? 'Enabled' : 'Disabled'} /> },
                {
                  header: 'Actions',
                  cell: (r) => (
                    <span className="so-pf__actions">
                      <Link to={scheduleDetailPath(r.id, website.id)} className="so-pf__icon-link" aria-label={`View schedule ${r.name || r.id}`}><Eye size={16} /></Link>
                      {canWrite && <Link to={scheduleSettingsPath(website.id)} aria-label={`Change schedule ${r.name || r.id} in Settings`}>Change in Settings</Link>}
                    </span>
                  ),
                },
              ]}
            />
          </div>
        )}
      </WebsiteGate>
    </div>
  );
}
