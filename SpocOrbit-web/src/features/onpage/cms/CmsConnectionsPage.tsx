import { useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Drawer } from '../../../components/Drawer';
import { Field } from '../../../components/Field';
import { showToast } from '../../../components/Toast';
import { deleteCmsConnection, disableCmsConnection, enableCmsConnection, listCmsConnections, testCmsConnection, updateCmsConnection } from '../../../api/cmsApi';
import type { CmsConnection, CmsConnectionListParams } from '../../../types/cms';
import { formatDateTime } from '../lib';
import { useUrlState } from '../auditMonitoring/hooks';
import { oneOf } from '../auditMonitoring/lib';
import { MdTable } from '../metadata/MdTable';
import { ConfirmDialog } from '../recommendations/ConfirmDialog';
import { CmsPage, CmsStatusBadge, NoPermission, type CmsCtx } from './Bits';
import { ConnectionDetail } from './ConnectionDetail';
import { CONNECTION_STATUSES, TEST_FAILURE_TEXT, cmsConnectPath, cmsConnectionPath, cmsErrorMessage, formatOps, humanize } from './lib';

// DG-ON-015 (FE-ON-015.3): connection list and management. A disabled connection can be enabled again; it then needs a new test.

function EditPanel({ websiteId, c, onClose, onSaved }: { websiteId: string; c: CmsConnection; onClose: () => void; onSaved: () => void }) {
  const [name, setName] = useState(c.name);
  const [ident, setIdent] = useState(c.siteIdentifier ?? '');
  const [error, setError] = useState<string | null>(null);
  const [fieldError, setFieldError] = useState<string | undefined>();
  const [saving, setSaving] = useState(false);

  const submit = async (ev: FormEvent) => {
    ev.preventDefault();
    if (saving) return;
    if (!name.trim()) { setFieldError('Connection name is required.'); return; }
    setFieldError(undefined);
    setError(null);
    setSaving(true);
    try {
      await updateCmsConnection(websiteId, c.id, { name: name.trim(), siteIdentifier: ident.trim() || undefined });
      showToast('Connection updated');
      onSaved();
    } catch (e) {
      setError(cmsErrorMessage(e));
    } finally {
      setSaving(false);
    }
  };

  return (
    <Card>
      <h2 className="so-card__title">Edit connection — {c.name}</h2>
      <form noValidate onSubmit={(e) => void submit(e)}>
        {error && <Alert variant="error">{error}</Alert>}
        <Field label="Connection Name" name="editConnectionName" value={name} required error={fieldError} onChange={(e) => setName(e.target.value)} />
        <Field label="CMS Website Identifier" name="editSiteIdentifier" value={ident} onChange={(e) => setIdent(e.target.value)} />
        <p className="so-text-muted">Only the name and identifier can be changed here. To change credentials, disconnect and connect again.</p>
        <div className="so-cms__foot">
          <Button type="submit" variant="primary" disabled={saving}>{saving ? 'Saving…' : 'Save'}</Button>
          <Button type="button" onClick={onClose} disabled={saving}>Cancel</Button>
        </div>
      </form>
    </Card>
  );
}

function Body({ websiteId, websiteName, access, providers }: CmsCtx) {
  const { params, update } = useUrlState();
  const [refresh, setRefresh] = useState(0);
  const [detail, setDetail] = useState<CmsConnection | null>(null);
  const [edit, setEdit] = useState<CmsConnection | null>(null);
  const [remove, setRemove] = useState<CmsConnection | null>(null);
  const [removing, setRemoving] = useState(false);
  const [removeError, setRemoveError] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);

  const listFilters = {
    websiteId,
    providerKey: oneOf(params.get('provider'), providers.map((p) => p.key)),
    status: oneOf(params.get('status'), CONNECTION_STATUSES),
    search: params.get('q')?.trim() || undefined,
  };

  const act = async (what: 'test' | 'disable' | 'enable', c: CmsConnection) => {
    if (busyId) return;
    setBusyId(c.id);
    try {
      if (what === 'test') {
        const r = await testCmsConnection(websiteId, c.id);
        showToast(r.success ? 'Connection test passed' : TEST_FAILURE_TEXT[r.failure ?? 'Unknown']);
      } else if (what === 'enable') {
        await enableCmsConnection(websiteId, c.id);
        showToast('Connection enabled. Test it before publishing.');
      } else {
        await disableCmsConnection(websiteId, c.id);
        showToast('Connection disabled');
      }
      setRefresh((n) => n + 1);
    } catch (e) {
      showToast(cmsErrorMessage(e));
    } finally {
      setBusyId(null);
    }
  };

  const confirmRemove = async () => {
    if (!remove || removing) return;
    setRemoving(true);
    setRemoveError(null);
    try {
      await deleteCmsConnection(websiteId, remove.id);
      showToast('CMS disconnected');
      setRemove(null);
      setRefresh((n) => n + 1);
    } catch (e) {
      setRemoveError(cmsErrorMessage(e));
    } finally {
      setRemoving(false);
    }
  };

  return (
    <>
      {!access.canManage && <NoPermission what="manage CMS connections" />}
      {edit && access.canManage && <EditPanel websiteId={websiteId} c={edit} onClose={() => setEdit(null)} onSaved={() => { setEdit(null); setRefresh((n) => n + 1); }} />}
      <MdTable<CmsConnection, CmsConnectionListParams>
        name="CMS connections" noun="connections" scope={`${websiteId}|${refresh}`} params={params} update={update}
        searchLabel="Search connections" searchPlaceholder="Search by connection name..."
        emptyTitle="No CMS connections" emptyText="Connect a CMS to apply approved SEO changes to this website."
        listFilters={listFilters}
        filters={[
          { param: 'provider', label: 'CMS Provider', options: providers.map((p) => ({ value: p.key, label: p.name })) },
          { param: 'status', label: 'Connection Status', options: CONNECTION_STATUSES.map((s) => ({ value: s, label: humanize(s) })) },
        ]}
        trailing={<>
          <Button type="button" onClick={() => update({ q: undefined, provider: undefined, status: undefined, page: undefined })}>Clear All</Button>
          {access.canConnect && <Link to={cmsConnectPath(websiteId)} className="btn so-btn so-btn-primary">Add Connection</Link>}
        </>}
        rowKey={(r) => r.id}
        load={(p, signal) => listCmsConnections(p, signal)}
        columns={[
          { header: 'Connection Name', cell: (r) => r.name },
          { header: 'Website', cell: () => websiteName },
          { header: 'CMS Provider', cell: (r) => r.providerName },
          { header: 'Connection Status', cell: (r) => <CmsStatusBadge status={r.status} /> },
          { header: 'Supported Operations', cell: (r) => formatOps(r.supportedOperations) },
          { header: 'Last Tested', cell: (r) => formatDateTime(r.lastTestedAt) },
          { header: 'Created Date', cell: (r) => formatDateTime(r.createdAt) },
          {
            header: 'Actions',
            cell: (r) => (
              <span className="so-pf__actions">
                <Button type="button" onClick={() => setDetail(r)} aria-label={`View details of ${r.name}`}>Details</Button>
                {access.canManage && (
                  <>
                    <Button type="button" onClick={() => setEdit(r)} aria-label={`Edit ${r.name}`}>Edit</Button>
                    <Button type="button" onClick={() => void act('test', r)} disabled={busyId === r.id} aria-label={`Test connection ${r.name}`}>Test</Button>
                    {r.status === 'Disabled'
                      ? <Button type="button" onClick={() => void act('enable', r)} disabled={busyId === r.id} aria-label={`Enable ${r.name}`}>Enable</Button>
                      : <Button type="button" onClick={() => void act('disable', r)} disabled={busyId === r.id} aria-label={`Disable ${r.name}`}>Disable</Button>}
                    <Button type="button" variant="danger" onClick={() => { setRemoveError(null); setRemove(r); }} aria-label={`Disconnect ${r.name}`}>Disconnect</Button>
                  </>
                )}
              </span>
            ),
          },
        ]}
      />
      {detail && (
        <Drawer title={`Connection — ${detail.name}`} onClose={() => setDetail(null)}>
          <ConnectionDetail c={detail} websiteName={websiteName} />
          <Link to={cmsConnectionPath(detail.id, websiteId)}>Open full page</Link>
        </Drawer>
      )}
      {remove && (
        <ConfirmDialog title="Disconnect CMS" confirmLabel="Disconnect" busyLabel="Disconnecting…" busy={removing} error={removeError} danger onConfirm={() => void confirmRemove()} onClose={() => setRemove(null)}>
          <p>Disconnect <strong>{remove.name}</strong> ({remove.providerName})? Changes already published to your CMS are not reverted, and no new changes can be applied through this connection.</p>
        </ConfirmDialog>
      )}
    </>
  );
}

export function CmsConnectionsPage() {
  return (
    <CmsPage title="CMS Integrations" description="Manage your website CMS connections and permissions." crumb="Connections">
      {(ctx) => <Body {...ctx} />}
    </CmsPage>
  );
}
