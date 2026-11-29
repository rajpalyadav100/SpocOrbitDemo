import { useCallback, useState } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Copy, Download, Eye, Pencil, Plus } from '../../../components/icons';
import { showToast } from '../../../components/Toast';
import { exportRecommendations, listRecommendations } from '../../../api/recommendationsApi';
import type { RecBulkAction, RecListItem, RecPriority, RecStatus } from '../../../types/recommendations';
import { formatDateTime, formatNumber, pagePath } from '../lib';
import { FilterSelect, SearchBox, type TabProps } from '../pageFacts/Controls';
import { useRequest } from '../pageFacts/hooks';
import { saveBlob } from '../metadata/lib';
import { Chip, UrlCell } from '../metadata/MdTable';
import { ActionMenu, type MenuItem } from '../sitemap/ActionMenu';
import { ApproveDialog, DismissDialog } from './ActionDialogs';
import { BulkActionDialog, type BulkRequest } from './BulkActionDialog';
import { PAGE_SIZES, REC_PRIORITIES, REC_SOURCES, REC_STATUSES, REC_TYPES, can, opts, pageOf, recDetailPath, recEditPath, recErrorMessage, recFiltersFromUrl, recLabel, recNewPath, sizeOf } from './lib';
import { useRecAction } from './useRecAction';

// FE-ON-011.2: the recommendations list. Search, filters, paging and export run on the server; filters live in the URL so paging keeps them.
// The row and bulk actions shown are the ones the server lists in `allowedActions`; a server refusal is shown too, never assumed away.

interface Props extends Omit<TabProps, 'auditId'> {
  auditId?: string;
  /** Bumped after a change so the table reloads from the backend. */
  tableVersion: number;
  canCreate: boolean;
  /** The signed-in role may use bulk actions (the server still decides per record). */
  canBulk: boolean;
  onChanged: () => void;
}

const allOr = (options: ReadonlyArray<{ value: string; label: string }>) => [{ value: '', label: 'All' }, ...options];
const FILTER_KEYS = ['q', 'type', 'priority', 'status', 'source', 'tag', 'from', 'to'] as const;

export function ListTab({ websiteId, auditId, params, update, tableVersion, canCreate, canBulk, onChanged }: Props) {
  const page = pageOf(params);
  const size = sizeOf(params);
  const filters = recFiltersFromUrl(params, auditId);
  const filtered = FILTER_KEYS.some((k) => params.get(k));

  const [selected, setSelected] = useState<string[]>([]);
  const [bulkChoice, setBulkChoice] = useState<{ priority: RecPriority | ''; status: RecStatus | '' }>({ priority: '', status: '' });
  const [bulk, setBulk] = useState<BulkRequest | null>(null);
  const [approving, setApproving] = useState<RecListItem | null>(null);
  const [dismissing, setDismissing] = useState<RecListItem | null>(null);
  const [exporting, setExporting] = useState(false);
  const [exportError, setExportError] = useState<string | null>(null);
  const rowAction = useRecAction();

  const list = useRequest(
    `list|${websiteId}|${auditId ?? ''}|${tableVersion}|${page}|${size}|${JSON.stringify(filters)}`,
    (signal) => listRecommendations(websiteId, { pageNumber: page, pageSize: size, ...filters }, signal),
    true,
  );
  const data = list.data;
  // Selection only counts rows that are on screen now, so ids from a previous page or filter are ignored.
  const visibleIds = new Set((data?.items ?? []).map((r) => r.id));
  const chosen = selected.filter((id) => visibleIds.has(id));
  const allChecked = !!data && data.items.length > 0 && chosen.length === data.items.length;

  const onSearch = useCallback((v: string) => update({ q: v || undefined, page: undefined }), [update]);
  // GAP-31: tag filter (debounced like the search box, kept in the URL as `tag`).
  const onTag = useCallback((v: string) => update({ tag: v || undefined, page: undefined }), [update]);
  const setFilter = (key: string, v: string) => update({ [key]: v || undefined, page: undefined });
  const clearAll = () => update({ ...Object.fromEntries(FILTER_KEYS.map((k) => [k, undefined])), page: undefined });
  const toggle = (id: string) => setSelected((s) => (s.includes(id) ? s.filter((x) => x !== id) : [...s, id]));

  const done = () => {
    setSelected([]);
    onChanged();
  };

  const doExport = async () => {
    if (exporting) return;
    setExporting(true);
    setExportError(null);
    try {
      const file = await exportRecommendations(websiteId, filters);
      saveBlob(file.blob, file.filename);
      showToast('Export ready.');
    } catch (e) {
      setExportError(recErrorMessage(e));
    } finally {
      setExporting(false);
    }
  };

  const startBulk = (action: RecBulkAction) => {
    if (action === 'changePriority' && !bulkChoice.priority) return;
    if (action === 'changeStatus' && !bulkChoice.status) return;
    setBulk({ action, priority: action === 'changePriority' ? (bulkChoice.priority as RecPriority) : undefined, status: action === 'changeStatus' ? (bulkChoice.status as RecStatus) : undefined });
  };

  const titles = Object.fromEntries((data?.items ?? []).map((r) => [r.id, r.title]));
  const last = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1;
  const from = params.toString();

  return (
    <div>
      <div className="so-pf__controls">
        <SearchBox value={params.get('q') ?? ''} label="Search recommendations" placeholder="Search by page URL, recommendation or issue..." onSearch={onSearch} />
        <FilterSelect label="Type" value={params.get('type') ?? ''} options={allOr(opts(REC_TYPES))} onChange={(v) => setFilter('type', v)} />
        <FilterSelect label="Priority" value={params.get('priority') ?? ''} options={allOr(opts(REC_PRIORITIES))} onChange={(v) => setFilter('priority', v)} />
        <FilterSelect label="Status" value={params.get('status') ?? ''} options={allOr(opts(REC_STATUSES))} onChange={(v) => setFilter('status', v)} />
        <FilterSelect label="Source" value={params.get('source') ?? ''} options={allOr(opts(REC_SOURCES))} onChange={(v) => setFilter('source', v)} />
        <SearchBox value={params.get('tag') ?? ''} label="Filter by tag" placeholder="Filter by tag..." onSearch={onTag} />
        <label className="so-pf__filter"><span>From:</span><input type="date" value={filters.dateFrom ?? ''} onChange={(e) => setFilter('from', e.target.value)} /></label>
        <label className="so-pf__filter"><span>To:</span><input type="date" value={filters.dateTo ?? ''} onChange={(e) => setFilter('to', e.target.value)} /></label>
        {filtered && <Button type="button" onClick={clearAll}>Clear All</Button>}
        {canCreate && <Link to={recNewPath(websiteId, auditId)} className="btn so-btn so-btn-primary so-onpage__btn"><Plus size={16} />Create Recommendation</Link>}
        <Button type="button" className="so-onpage__btn" onClick={() => void doExport()} disabled={exporting}><Download size={16} />{exporting ? 'Exporting…' : 'Export CSV'}</Button>
      </div>

      {exportError && <Alert variant="error">{exportError}</Alert>}
      {rowAction.error && <Alert variant="error">{rowAction.error}</Alert>}
      {list.error && <Alert variant="error">{list.error} <Button type="button" onClick={() => list.reload()}>Retry</Button></Alert>}
      {list.loading && !data && <div className="so-skeleton so-pf__skeleton" role="status" aria-label="Loading recommendations" />}

      {canBulk && chosen.length > 0 && (
        <section className="so-rec__bulk" aria-label="Bulk actions">
          <p className="mb-0" role="status">{chosen.length} selected</p>
          <Button type="button" onClick={() => startBulk('approve')}>Approve Selected</Button>
          <Button type="button" onClick={() => startBulk('dismiss')}>Dismiss Selected</Button>
          <label className="so-pf__filter">
            <span>Priority:</span>
            <select value={bulkChoice.priority} onChange={(e) => setBulkChoice((c) => ({ ...c, priority: e.target.value as RecPriority | '' }))}>
              <option value="">Select…</option>
              {REC_PRIORITIES.map((p) => <option key={p} value={p}>{p}</option>)}
            </select>
          </label>
          <Button type="button" disabled={!bulkChoice.priority} onClick={() => startBulk('changePriority')}>Change Priority</Button>
          <label className="so-pf__filter">
            <span>Status:</span>
            <select value={bulkChoice.status} onChange={(e) => setBulkChoice((c) => ({ ...c, status: e.target.value as RecStatus | '' }))}>
              <option value="">Select…</option>
              {REC_STATUSES.map((s) => <option key={s} value={s}>{recLabel(s)}</option>)}
            </select>
          </label>
          <Button type="button" disabled={!bulkChoice.status} onClick={() => startBulk('changeStatus')}>Change Status</Button>
        </section>
      )}

      {data && data.items.length === 0 && (
        <div className="so-empty">
          <div className="so-empty__title">{filtered ? 'No recommendations match your filters' : 'No recommendations yet'}</div>
          <div className="so-text-muted mb-2">{filtered ? 'Change the search or filters to see more recommendations.' : 'Generate recommendations from an audit or create one.'}</div>
          {filtered && <Button type="button" onClick={clearAll}>Clear All</Button>}
        </div>
      )}

      {data && data.items.length > 0 && (
        <>
          <div className="so-table-scroll" aria-busy={list.loading}>
            <table className="so-table so-pf__table so-md__table" aria-label="Recommendations">
              <thead>
                <tr>
                  <th scope="col">
                    {canBulk && (
                      <input type="checkbox" aria-label="Select all recommendations on this page" checked={allChecked}
                        onChange={() => setSelected(allChecked ? [] : data.items.map((r) => r.id))} />
                    )}
                  </th>
                  <th scope="col">Page URL</th>
                  <th scope="col">Recommendation</th>
                  <th scope="col">Type</th>
                  <th scope="col">Priority</th>
                  <th scope="col">Status</th>
                  <th scope="col">Source</th>
                  <th scope="col">Updated</th>
                  <th scope="col"><span className="visually-hidden">Actions</span></th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((r) => {
                  const name = r.title;
                  const detail = recDetailPath(r.id, websiteId, auditId, from);
                  const items: MenuItem[] = [{ label: 'View details', to: detail }];
                  if (can(r, 'edit')) items.push({ label: 'Edit recommendation', to: recEditPath(r.id, websiteId, auditId) });
                  if (can(r, 'approve')) items.push({ label: 'Approve', onSelect: () => setApproving(r) });
                  if (can(r, 'dismiss')) items.push({ label: 'Dismiss', onSelect: () => setDismissing(r) });
                  return (
                    <tr key={r.id}>
                      <td>
                        {canBulk && <input type="checkbox" aria-label={`Select ${name}`} checked={chosen.includes(r.id)} onChange={() => toggle(r.id)} />}
                      </td>
                      <td><UrlCell to={detail} url={r.pageUrl} path={pagePath(r.pageUrl)} /></td>
                      <td>{r.title}</td>
                      <td>{recLabel(r.type)}</td>
                      <td><Chip value={r.priority} /></td>
                      <td><Chip value={r.status} label={recLabel(r.status)} /></td>
                      <td>{recLabel(r.source)}</td>
                      <td>{formatDateTime(r.updatedAt)}</td>
                      <td>
                        <span className="so-pf__actions">
                          <Link className="so-pf__icon-link" to={detail} aria-label={`View ${name}`} title="View details"><Eye size={16} /></Link>
                          {can(r, 'edit') && <Link className="so-pf__icon-link" to={recEditPath(r.id, websiteId, auditId)} aria-label={`Edit ${name}`} title="Edit recommendation"><Pencil size={16} /></Link>}
                          {can(r, 'copy') && r.hasSuggestion && (
                            <button type="button" className="so-pf__icon-link" aria-label={`Copy suggestion of ${name}`} title="Copy suggestion" disabled={rowAction.busy}
                              onClick={() => void rowAction.copySuggestion(websiteId, r.id)}><Copy size={16} /></button>
                          )}
                          <ActionMenu label={name} items={items} />
                        </span>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>

          <nav className="so-md__pager" aria-label="Recommendations pagination">
            <p className="mb-0" role="status" aria-live="polite">
              Showing {((page - 1) * data.pageSize + 1).toLocaleString()}–{Math.min(page * data.pageSize, data.totalCount).toLocaleString()} of {formatNumber(data.totalCount)} recommendations
            </p>
            <label className="so-md__size">
              <span>Rows per page:</span>
              <select value={size} onChange={(e) => update({ size: Number(e.target.value) === PAGE_SIZES[0] ? undefined : e.target.value, page: undefined })}>
                {PAGE_SIZES.map((s) => <option key={s} value={s}>{s}</option>)}
              </select>
            </label>
            <div className="so-md__pages">
              <button type="button" className="so-pf__pager-btn" disabled={page <= 1} onClick={() => update({ page: page - 1 > 1 ? String(page - 1) : undefined })} aria-label="Previous page"><span aria-hidden="true">‹</span></button>
              <span aria-current="page">Page {page} of {last}</span>
              <button type="button" className="so-pf__pager-btn" disabled={page >= last} onClick={() => update({ page: String(page + 1) })} aria-label="Next page"><span aria-hidden="true">›</span></button>
            </div>
          </nav>
        </>
      )}

      {bulk && <BulkActionDialog websiteId={websiteId} ids={chosen} titles={titles} request={bulk} onClose={() => setBulk(null)} onDone={done} />}
      {approving && <ApproveDialog websiteId={websiteId} item={approving} onClose={() => setApproving(null)} onDone={onChanged} />}
      {dismissing && <DismissDialog websiteId={websiteId} item={dismissing} onClose={() => setDismissing(null)} onDone={onChanged} />}
    </div>
  );
}
