import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { useAppSelector } from '../../app/hooks';
import { listNotificationHistory } from '../../api/auditNotificationApi';
import type { AnHistoryItem, AnHistoryParams } from '../../types/auditNotification';
import { useSelectedWebsite } from './hooks';
import { ONPAGE_PATH, formatDateTimeLong, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { Clip, MdTable } from './metadata/MdTable';
import { AuditMonitoringNav } from './auditMonitoring/Bits';
import { useUrlState } from './auditMonitoring/hooks';
import { auditCode, oneOf } from './auditMonitoring/lib';
import { AdminOnly, StatusBadge, When } from './auditSchedule/Bits';
import { DELIVERY_STATUSES, isAdminRole, notificationsPath, statusLabel } from './auditSchedule/lib';

/**
 * FE-ON-013-F2.6: notification delivery history (administrators only). The backend filters by delivery status and pages only, shows the member id
 * (never the address) and has no detail endpoint, so the detail panel shows the selected row. Retry is automatic on the server; nothing to click.
 */
export function AuditNotificationHistoryPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const { params, update } = useUrlState();
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const [open, setOpen] = useState<AnHistoryItem | null>(null);

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-rec so-am">
      <OnPageHeader
        websiteId={website?.id}
        title="Notification History"
        description="Delivery history of audit and issue notifications."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, website?.id) }, { label: 'Notifications', to: notificationsPath(website?.id) }, { label: 'History' }]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <AuditMonitoringNav websiteId={website.id} />
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={() => update({ status: undefined, page: undefined })}>Clear all filters</Button>
                <Link to={notificationsPath(website.id)} className="btn so-btn so-onpage__btn">Preferences</Link>
              </div>
            </div>
            {!isAdminRole(roles) ? (
              <AdminOnly what="Notification delivery history" />
            ) : (
              <>
                <MdTable<AnHistoryItem, AnHistoryParams>
                  name="Notification history" noun="notifications" scope={website.id} params={params} update={update} noSearch
                  searchLabel="" searchPlaceholder="" emptyTitle="No notification history" emptyText="Notifications appear here once audit or issue events are delivered."
                  listFilters={{ status: oneOf(params.get('status'), DELIVERY_STATUSES) }}
                  filters={[{ param: 'status', label: 'Delivery', options: DELIVERY_STATUSES.map((s) => ({ value: s, label: s })) }]}
                  rowKey={(r) => r.id}
                  load={(p, signal) => listNotificationHistory(website.id, p, signal)}
                  columns={[
                    { header: 'Event Type', cell: (r) => statusLabel(r.eventType) },
                    { header: 'Channel', cell: () => 'Email' },
                    { header: 'Recipient', cell: (r) => <span title={r.userId}>Member {auditCode(r.userId)}</span> },
                    { header: 'Created At', cell: (r) => <When value={r.createdAt} /> },
                    { header: 'Attempts', cell: (r) => r.attempts },
                    { header: 'Delivery Status', cell: (r) => <span><StatusBadge value={r.status} />{r.retryPending ? <span className="so-text-muted"> (retry pending)</span> : null}</span> },
                    { header: 'Error', cell: (r) => (r.error ? <Clip text={r.error} max={220} /> : <span className="so-am__na">—</span>) },
                    { header: 'Actions', cell: (r) => <button type="button" className="btn so-btn" onClick={() => setOpen(r)} aria-label={`View details of ${statusLabel(r.eventType)} notification ${auditCode(r.id)}`}>View Details</button> },
                  ]}
                />
                {open && (
                  <Card>
                    <div className="so-am__head">
                      <h3 className="so-card__title" id="notification-detail">Notification details</h3>
                      <Button onClick={() => setOpen(null)}>Close</Button>
                    </div>
                    {open.status === 'Failed' && <Alert variant="error">Delivery failed{open.error ? `: ${open.error}` : '.'}</Alert>}
                    <dl className="so-am__facts">
                      <div><dt>Event</dt><dd>{statusLabel(open.eventType)}</dd></div>
                      <div><dt>Channel</dt><dd>Email</dd></div>
                      <div><dt>Recipient</dt><dd title={open.userId}>Member {auditCode(open.userId)}</dd></div>
                      <div><dt>Delivery status</dt><dd><StatusBadge value={open.status} /></dd></div>
                      <div><dt>Attempts</dt><dd>{open.attempts}</dd></div>
                      <div><dt>Retry</dt><dd>{open.retryPending ? 'Another attempt is pending' : 'No retry pending'}</dd></div>
                      <div><dt>Created</dt><dd>{formatDateTimeLong(open.createdAt)}</dd></div>
                      <div><dt>Sent</dt><dd>{open.sentAt ? formatDateTimeLong(open.sentAt) : <span className="so-am__na">Not sent</span>}</dd></div>
                    </dl>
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
