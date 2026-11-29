import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Drawer } from '../../../components/Drawer';
import { Button } from '../../../components/Button';
import { listCmsAuditLogs } from '../../../api/cmsApi';
import type { CmsAuditEntry, CmsAuditParams } from '../../../types/cms';
import { formatDateTime } from '../lib';
import { useUrlState } from '../auditMonitoring/hooks';
import { oneOf } from '../auditMonitoring/lib';
import { MdTable } from '../metadata/MdTable';
import { CmsPage, CmsStatusBadge, Facts, NoPermission, type CmsCtx } from './Bits';
import { AUDIT_ACTIONS, cmsProgressPath, humanize } from './lib';

// DG-ON-015 (FE-ON-015.10): CMS audit history. Read-only: there is no edit or delete action. The backend filters by one exact action and by change id
// only, so those are the only filters offered; `?q=<changeId>` (one id, or the comma-separated ids of a preview) is how the progress and results pages
// link here. The audit records carry no page URL, provider or organization name, so no empty columns are shown for them.

function Body({ websiteId, access }: CmsCtx) {
  const { params, update } = useUrlState();
  const [open, setOpen] = useState<CmsAuditEntry | null>(null);
  if (!access.canViewAudit) return <NoPermission what="view the CMS audit history" />;

  const listFilters = {
    websiteId,
    action: oneOf(params.get('action'), AUDIT_ACTIONS),
    changeId: params.get('q')?.trim() || undefined,
  };

  return (
    <>
      <MdTable<CmsAuditEntry, CmsAuditParams>
        name="CMS audit log" noun="audit records" scope={`${websiteId}|${listFilters.changeId ?? ''}`} params={params} update={update} noSearch
        searchLabel="Search audit log" searchPlaceholder=""
        emptyTitle="No audit records" emptyText="CMS actions will be recorded here."
        listFilters={listFilters}
        filters={[{ param: 'action', label: 'Action', options: AUDIT_ACTIONS.map((a) => ({ value: a, label: humanize(a) })) }]}
        rowKey={(r) => r.id}
        load={(p, signal) => listCmsAuditLogs(p, signal)}
        columns={[
          { header: 'Timestamp', cell: (r) => formatDateTime(r.timestamp) },
          { header: 'User', cell: (r) => r.user },
          { header: 'Action', cell: (r) => humanize(r.action) },
          { header: 'Result', cell: (r) => <CmsStatusBadge status={r.status} /> },
          { header: 'Application ID', cell: (r) => (r.changeId ? <Link to={cmsProgressPath(r.changeId, websiteId)}>{r.changeId}</Link> : '—') },
          { header: 'Actions', cell: (r) => <Button type="button" onClick={() => setOpen(r)} aria-label={`View audit event ${r.id}`}>Details</Button> },
        ]}
      />
      {open && (
        <Drawer title="Audit event" onClose={() => setOpen(null)}>
          <Facts items={[
            ['Audit Event ID', open.id], ['User', open.user], ['Action', humanize(open.action)], ['Recommendation', open.recommendation ?? '—'],
            ['Before Value', open.before ?? '—'], ['After Value', open.after ?? '—'], ['CMS Response Summary', open.cmsResponse ?? '—'],
            ['Action Result', open.result ?? open.status], ['Timestamp', formatDateTime(open.timestamp)],
          ]} />
        </Drawer>
      )}
    </>
  );
}

export function CmsAuditPage() {
  return (
    <CmsPage title="CMS Change Audit Log" description="A complete history of all publish, update and rollback actions." crumb="Audit Log">
      {(ctx) => <Body {...ctx} />}
    </CmsPage>
  );
}
