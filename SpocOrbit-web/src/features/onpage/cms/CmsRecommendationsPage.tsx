import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { createCmsPreview, listCmsConnections, listCmsRecommendations } from '../../../api/cmsApi';
import { newIdempotencyKey } from '../../../api/verificationApi';
import type { CmsRecommendation, CmsRecommendationParams } from '../../../types/cms';
import { useWebsiteData } from '../hooks';
import { useUrlState } from '../auditMonitoring/hooks';
import { oneOf } from '../auditMonitoring/lib';
import { MdTable } from '../metadata/MdTable';
import { REC_PRIORITIES, REC_STATUSES, recDetailPath } from '../recommendations/lib';
import { CmsPage, NoPermission, type CmsCtx } from './Bits';
import { cmsConnectionsPath, cmsErrorMessage, cmsPreviewPath, humanize } from './lib';

// DG-ON-015 (FE-ON-015.4): choose eligible recommendations for the selected CMS connection. Nothing is applied from this page: "Preview Selected
// Changes" only creates a preview. Search covers page URL and title (the table has one search box).

const loadConnected = (websiteId: string) => listCmsConnections({ websiteId, status: 'Connected', pageNumber: 1, pageSize: 100 });
const COMPAT = ['Compatible', 'Incompatible'];
const short = (v: string | null) => (v ? (v.length > 80 ? `${v.slice(0, 80)}…` : v) : '—');

function Body({ websiteId, access }: CmsCtx) {
  const navigate = useNavigate();
  const { params, update } = useUrlState();
  const conns = useWebsiteData(websiteId, loadConnected);
  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set());
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const list = conns.data?.items ?? [];
  const conn = list.find((c) => c.id === params.get('connectionId')) ?? list[0];
  const ops = conn?.supportedOperations ?? [];

  const listFilters = {
    websiteId,
    connectionId: conn?.id,
    type: oneOf(params.get('type'), ops),
    priority: oneOf(params.get('priority'), REC_PRIORITIES),
    status: oneOf(params.get('status'), REC_STATUSES),
    compatibility: oneOf(params.get('compat'), COMPAT),
    search: params.get('q')?.trim() || undefined,
  };

  const eligible = (r: CmsRecommendation) => r.compatible && !!ops.includes(r.type);
  const reason = (r: CmsRecommendation) => r.ineligibleReason ?? (r.compatible ? `Not supported by ${conn?.providerName ?? 'this CMS'}.` : 'Not compatible with this CMS.');
  const toggle = (id: string) => setSelected((s) => { const n = new Set(s); if (n.has(id)) n.delete(id); else n.add(id); return n; });

  const preview = async () => {
    if (busy || !conn || selected.size === 0) return;
    setBusy(true);
    setError(null);
    try {
      const p = await createCmsPreview({ websiteId, connectionId: conn.id, recommendationIds: Array.from(selected) }, newIdempotencyKey());
      navigate(cmsPreviewPath(p.changeId, websiteId));
    } catch (e) {
      setError(cmsErrorMessage(e, 'The preview could not be generated.'));
      setBusy(false);
    }
  };

  if (conns.loading && !conns.data) return <div className="so-skeleton" role="status" aria-label="Loading connections" />;
  if (conns.error) return <Alert variant="error">{conns.error} <Button type="button" onClick={() => conns.reload()}>Retry</Button></Alert>;
  if (!conn) {
    return (
      <Card>
        <div className="so-empty">
          <div className="so-empty__title">No connected CMS</div>
          <div className="so-text-muted mb-2">Connect a CMS before selecting recommendations to apply.</div>
          <Link to={cmsConnectionsPath(websiteId)} className="btn so-btn">Back to CMS Connections</Link>
        </div>
      </Card>
    );
  }

  return (
    <>
      {!access.canApprove && <NoPermission what="approve changes (you can still preview them)" />}
      <div className="so-cms__row">
        <label htmlFor="cms-conn" className="so-label">CMS connection</label>
        <select id="cms-conn" className="so-field" value={conn.id} onChange={(e) => { setSelected(new Set()); update({ connectionId: e.target.value, page: undefined }); }}>
          {list.map((c) => <option key={c.id} value={c.id}>{c.name} ({c.providerName})</option>)}
        </select>
      </div>
      {error && <Alert variant="error">{error}</Alert>}
      <MdTable<CmsRecommendation, CmsRecommendationParams>
        name="CMS recommendations" noun="recommendations" scope={`${websiteId}|${conn.id}`} params={params} update={update}
        searchLabel="Search recommendations" searchPlaceholder="Search by page URL or title..."
        emptyTitle="No recommendations available" emptyText="Run an audit and generate recommendations first."
        listFilters={listFilters}
        filters={[
          { param: 'type', label: 'Recommendation Type', options: ops.map((o) => ({ value: o, label: humanize(o) })) },
          { param: 'priority', label: 'Priority', options: REC_PRIORITIES.map((p) => ({ value: p, label: p })) },
          { param: 'status', label: 'Status', options: REC_STATUSES.map((s) => ({ value: s, label: humanize(s) })) },
          { param: 'compat', label: 'CMS Compatibility', options: COMPAT.map((c) => ({ value: c, label: c })) },
        ]}
        trailing={<Button type="button" onClick={() => update({ q: undefined, type: undefined, priority: undefined, status: undefined, compat: undefined, page: undefined })}>Clear All</Button>}
        rowKey={(r) => r.id}
        load={(p, signal) => listCmsRecommendations(p, signal)}
        columns={[
          {
            header: 'Select',
            cell: (r) => (
              <span>
                <input type="checkbox" checked={selected.has(r.id)} disabled={!eligible(r)} onChange={() => toggle(r.id)} aria-label={`Select ${r.title} on ${r.pageUrl}`} />
                {!eligible(r) && <span className="so-text-muted d-block">{reason(r)}</span>}
              </span>
            ),
          },
          { header: 'Page URL', cell: (r) => r.pageUrl },
          { header: 'Recommendation', cell: (r) => r.title },
          { header: 'Type', cell: (r) => humanize(r.type) },
          { header: 'Priority', cell: (r) => r.priority },
          { header: 'Current Value', cell: (r) => short(r.currentValue) },
          { header: 'Proposed Value', cell: (r) => short(r.proposedValue) },
          { header: 'CMS Compatibility', cell: (r) => (eligible(r) ? 'Compatible' : 'Incompatible') },
          { header: 'Status', cell: (r) => humanize(r.status) },
          { header: 'Actions', cell: (r) => <Link to={recDetailPath(r.id, websiteId)} aria-label={`View recommendation ${r.title}`}>View</Link> },
        ]}
      />
      <div className="so-cms__foot" role="group" aria-label="Selection actions">
        <span role="status" aria-live="polite">{selected.size} selected</span>
        <Link to={cmsConnectionsPath(websiteId)} className="btn so-btn">Back to CMS Connections</Link>
        <Button type="button" onClick={() => setSelected(new Set())} disabled={selected.size === 0 || busy}>Clear Selection</Button>
        <Button type="button" variant="primary" onClick={() => void preview()} disabled={selected.size === 0 || busy}>{busy ? 'Generating preview…' : 'Preview Selected Changes'}</Button>
      </div>
    </>
  );
}

export function CmsRecommendationsPage() {
  return (
    <CmsPage title="SEO Recommendations — Apply Changes" description="Select SEO recommendations to preview before applying them to your CMS." crumb="Recommendations">
      {(ctx) => <Body {...ctx} />}
    </CmsPage>
  );
}
