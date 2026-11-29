import { useCallback, useEffect, useState } from 'react';
import { getProblemDashboard } from '../../api/problemsApi';
import { toErrorMessage } from '../../api/client';
import { updateSeoFindingStatus } from '../../api/seoApi';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Breadcrumbs } from '../../components/Breadcrumbs';
import { PageHeader } from '../../components/PageHeader';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { Dialog } from '../../components/Dialog';
import { showToast } from '../../components/Toast';
import type { Problem } from '../../types/problems';
import { useSelectedWebsite } from '../onpage/hooks';
import { formatNumber, withWebsite } from '../onpage/lib';
import { WebsiteGate } from '../onpage/components/WebsiteGate';
import { WebsiteSelector } from '../onpage/components/WebsiteSelector';
import { isAdminRole } from '../onpage/auditSchedule/lib';
import { useUrlState } from '../onpage/auditMonitoring/hooks';
import { PAGE_SIZES, pageNumberOf, pageSizeOf, pageWindow } from '../onpage/metadata/lib';
import { FilterSelect, SearchBox } from '../onpage/pageFacts/Controls';
import { useRequest } from '../onpage/pageFacts/hooks';
import { nextSort } from '../onpage/pageFacts/lib';
import { httpStatusOf } from '../verification/lib';
import { SeoFindingDetail } from './SeoFindingDetail';
import { SeoFindingsTable } from './SeoFindingsTable';
import {
  DEFAULT_SORT, SEO_CATEGORIES, SEVERITY_OPTIONS, SORT_OPTIONS, STATUS_OPTIONS, hasActiveFilters, sortOf, toFindingFilters, type ListStatusChange,
} from './seoIssuesLib';
import { DASHBOARD_PATH } from '../../routes/paths';

const withAll = (options: ReadonlyArray<{ value: string; label: string }>) => [{ value: '', label: 'All' }, ...options];
const eligible = (items: Problem[], status: ListStatusChange) => items.filter((i) => (status === 'Ignored' ? i.status === 'Open' : i.status === 'Ignored'));
const fmt = (n: number | undefined) => (n === undefined ? '—' : formatNumber(n));

interface Confirm { status: ListStatusChange; items: Problem[] }
interface Outcome { ok: number; failed: number; message?: string }

/**
 * FE-ON-016: SEO Issues - Findings. Server-side search, filters, sort and paging (kept in the URL) over GET /v1/problems?source=Seo.
 * Status changes use the existing per-finding PATCH (Open / Ignored); the API has no bulk or findings-export endpoint, so bulk
 * runs one request per finding and reports partial failures, and export is not offered.
 */
export function SeoIssuesPage() {
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const canManage = isAdminRole(roles);
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const { params, update } = useUrlState();
  const websiteId = website?.id;

  const filters = websiteId ? toFindingFilters(params, websiteId) : null;
  const sort = sortOf(params);
  const page = pageNumberOf(params);
  const size = pageSizeOf(params);
  const requestKey = filters ? JSON.stringify(filters) : null;

  const [forbidden, setForbidden] = useState(false);
  const list = useRequest(
    requestKey,
    async (signal) => {
      try {
        setForbidden(false);
        return await getProblemDashboard(filters!, signal);
      } catch (e) {
        if (httpStatusOf(e) === 403) setForbidden(true);
        throw e;
      }
    },
    true,
  );

  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set());
  const [viewing, setViewing] = useState<Problem | null>(null);
  const [confirm, setConfirm] = useState<Confirm | null>(null);
  const [busy, setBusy] = useState(false);
  const [outcome, setOutcome] = useState<Outcome | null>(null);
  const [searchReset, setSearchReset] = useState(0);
  const [bulkOpen, setBulkOpen] = useState(false);

  // New website, filters, sort or page: the selection no longer matches the rows on screen.
  useEffect(() => {
    setSelected(new Set());
    setOutcome(null);
  }, [requestKey]);

  const onSearch = useCallback((q: string) => update({ q: q || undefined, page: undefined }), [update]);
  const clearAll = () => {
    update({ q: undefined, category: undefined, severity: undefined, status: undefined, sort: undefined, page: undefined });
    setSearchReset((n) => n + 1);
  };

  const data = list.data;
  const items = data?.page.items ?? [];
  const total = data?.page.totalCount ?? 0;
  const last = Math.max(1, Math.ceil(total / (data?.page.pageSize ?? size)));
  const selectedItems = items.filter((i) => selected.has(i.id));
  const filtered = hasActiveFilters(params);

  const toggle = (id: string) => setSelected((s) => { const n = new Set(s); if (n.has(id)) n.delete(id); else n.add(id); return n; });
  const togglePage = (all: boolean) => setSelected(all ? new Set(items.map((i) => i.id)) : new Set());

  async function applyStatus() {
    if (!confirm || busy) return;
    const targets = eligible(confirm.items, confirm.status);
    setBusy(true);
    let ok = 0;
    const errors: string[] = [];
    // One request per finding, in order. Nothing is shown as changed until the list is reloaded from the API.
    for (const t of targets) {
      try {
        await updateSeoFindingStatus(t.websiteId, t.id, confirm.status);
        ok++;
      } catch (e) {
        errors.push(toErrorMessage(e));
      }
    }
    setBusy(false);
    setConfirm(null);
    setViewing(null);
    setSelected(new Set());
    setOutcome({ ok, failed: errors.length, message: errors[0] });
    if (ok > 0) {
      showToast(`${ok} finding${ok === 1 ? '' : 's'} updated`);
      list.reload();
    }
  }

  const verb = confirm?.status === 'Ignored' ? 'Ignore' : 'Reopen';
  const confirmTargets = confirm ? eligible(confirm.items, confirm.status) : [];

  return (
    <div className="so-onpage so-pf so-md so-fnd">
      <Breadcrumbs items={[{ label: 'Dashboard', to: DASHBOARD_PATH }, { label: 'Monitoring' }, { label: 'SEO Issues', to: withWebsite('/seo', websiteId) }, { label: 'Findings' }]} />
      <PageHeader
        title="SEO Issues – Findings"
        description="Problems found by the SEO scanner during crawls. Review, filter and take action."
        actions={website ? <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} /> : undefined}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <Card className="so-fnd__card">
            <div className="so-fnd__filters">
              <SearchBox key={searchReset} value={params.get('q') ?? ''} label="Search findings" placeholder="Search by issue code, issue title or page URL..." onSearch={onSearch} />
              <FilterSelect label="Category" value={params.get('category') ?? ''} options={withAll(SEO_CATEGORIES)} onChange={(v) => update({ category: v || undefined, page: undefined })} />
              <FilterSelect label="Severity" value={params.get('severity') ?? ''} options={withAll(SEVERITY_OPTIONS)} onChange={(v) => update({ severity: v || undefined, page: undefined })} />
              <FilterSelect label="Status" value={params.get('status') ?? ''} options={withAll(STATUS_OPTIONS)} onChange={(v) => update({ status: v || undefined, page: undefined })} />
              <button type="button" className="so-fnd__clear" onClick={clearAll}>Clear All</button>
              <div className="so-fnd__sort">
                <FilterSelect label="Sort" value={sort} options={SORT_OPTIONS.some((o) => o.value === sort) ? SORT_OPTIONS : [...SORT_OPTIONS, { value: sort, label: 'Custom (column sort)' }]} onChange={(v) => update({ sort: v === DEFAULT_SORT ? undefined : v, page: undefined })} />
              </div>
            </div>

            {forbidden && (
              <Card><div className="so-empty" role="alert">
                <div className="so-empty__title">Access denied</div>
                <div className="so-text-muted">You do not have permission to view SEO findings for this workspace.</div>
              </div></Card>
            )}
            {!forbidden && list.error && <Alert variant="error">{list.error} <Button type="button" onClick={() => list.reload()}>Retry</Button></Alert>}
            {outcome && (
              <Alert variant={outcome.failed > 0 ? 'error' : 'success'}>
                {outcome.failed === 0
                  ? `${outcome.ok} finding${outcome.ok === 1 ? '' : 's'} updated.`
                  : `${outcome.ok} updated, ${outcome.failed} failed. ${outcome.message ?? ''}`}
              </Alert>
            )}
            {!forbidden && list.loading && !data && <div className="so-skeleton so-pf__skeleton" role="status" aria-label="Loading findings" />}

            {data && !forbidden && (
              <>
                <div className="so-fnd__summary" role="group" aria-label="Issue summary" aria-busy={list.loading}>
                  <h2 className="so-fnd__total">{fmt(data.summary?.total)} Issues{data.totalCountCapped ? ' (list shows the first 10,000)' : ''}</h2>
                  <span className="so-badge so-sev--error so-fnd__sev">{fmt(data.summary?.errors)} Errors</span>
                  <span className="so-badge so-sev--warning so-fnd__sev">{fmt(data.summary?.warnings)} Warnings</span>
                  <span className="so-badge so-sev--info so-fnd__sev">{fmt(data.summary?.infos)} Info</span>
                  <div className="so-fnd__tools">
                    <span role="status" aria-live="polite" className="so-text-muted">{selected.size > 0 ? `${selected.size} selected` : ''}</span>
                    {selected.size > 0 && <button type="button" className="so-fnd__clear" onClick={() => setSelected(new Set())}>Clear selection</button>}
                    {canManage && (
                      <div className="so-fnd__bulkmenu">
                        <Button type="button" aria-haspopup="menu" aria-expanded={bulkOpen} disabled={busy} onClick={() => setBulkOpen((o) => !o)}>Bulk Actions ▾</Button>
                        {bulkOpen && (
                          <ul className="so-fnd__menu" role="menu" aria-label="Bulk actions">
                            <li role="none"><button type="button" role="menuitem" disabled={eligible(selectedItems, 'Ignored').length === 0} onClick={() => { setBulkOpen(false); setConfirm({ status: 'Ignored', items: selectedItems }); }}>Ignore selected</button></li>
                            <li role="none"><button type="button" role="menuitem" disabled={eligible(selectedItems, 'Open').length === 0} onClick={() => { setBulkOpen(false); setConfirm({ status: 'Open', items: selectedItems }); }}>Reopen selected</button></li>
                            {selected.size === 0 && <li role="none" className="so-text-muted so-fnd__menu-hint">Select findings first.</li>}
                          </ul>
                        )}
                      </div>
                    )}
                  </div>
                </div>

                {items.length === 0 ? (
                  <div className="so-empty">
                    <div className="so-empty__title">{filtered ? 'No findings match your filters' : 'No findings for this website'}</div>
                    <div className="so-text-muted mb-2">{filtered ? 'Change the search or filters to see more findings.' : 'Run a crawl to scan this website for SEO issues.'}</div>
                    {filtered && <Button type="button" onClick={clearAll}>Clear filters</Button>}
                  </div>
                ) : (
                  <>
                    <SeoFindingsTable items={items} sort={sort} onSort={(k) => update({ sort: nextSort(sort, k), page: undefined })} selected={selected} onToggle={toggle} onTogglePage={togglePage} onView={setViewing} />
                    <nav className="so-md__pager" aria-label="SEO findings pagination">
                      <p className="mb-0" role="status" aria-live="polite">
                        Showing {((page - 1) * data.page.pageSize + 1).toLocaleString()}–{Math.min(page * data.page.pageSize, total).toLocaleString()} of {formatNumber(total)} issues
                      </p>
                      <label className="so-md__size">
                        <span>Rows per page:</span>
                        <select value={size} onChange={(e) => update({ size: Number(e.target.value) === PAGE_SIZES[0] ? undefined : e.target.value, page: undefined })}>
                          {PAGE_SIZES.map((s) => <option key={s} value={s}>{s}</option>)}
                        </select>
                      </label>
                      <div className="so-md__pages">
                        <button type="button" className="so-pf__pager-btn" disabled={page <= 1} onClick={() => update({ page: page - 1 > 1 ? String(page - 1) : undefined })} aria-label="Previous page"><span aria-hidden="true">‹</span></button>
                        {pageWindow(page, last).map((n, i) => n === '…'
                          ? <span key={`gap-${i}`} aria-hidden="true">…</span>
                          : <button key={n} type="button" className={`so-pf__pager-btn${n === page ? ' so-md__page--current' : ''}`} aria-current={n === page ? 'page' : undefined} aria-label={`Page ${n}`} onClick={() => update({ page: n > 1 ? String(n) : undefined })}>{n}</button>)}
                        <button type="button" className="so-pf__pager-btn" disabled={page >= last} onClick={() => update({ page: String(page + 1) })} aria-label="Next page"><span aria-hidden="true">›</span></button>
                      </div>
                    </nav>
                  </>
                )}
              </>
            )}
          </Card>
        )}
      </WebsiteGate>

      {viewing && <SeoFindingDetail finding={viewing} canManage={canManage} onClose={() => setViewing(null)} onChangeStatus={(f, s) => setConfirm({ status: s, items: [f] })} />}

      {confirm && (
        <Dialog title={`${verb} ${confirmTargets.length} finding${confirmTargets.length === 1 ? '' : 's'}?`} onClose={() => !busy && setConfirm(null)}>
          <p>
            {confirm.status === 'Ignored'
              ? 'Ignored findings are treated as won\'t-fix. They reopen automatically if a later crawl detects the issue again.'
              : 'These findings will be marked Open again.'}
          </p>
          {confirm.items.length > confirmTargets.length && (
            <p className="so-text-muted">{confirm.items.length - confirmTargets.length} selected finding(s) cannot be changed this way and will be skipped.</p>
          )}
          <div className="so-dialog__foot">
            <Button type="button" onClick={() => setConfirm(null)} disabled={busy}>Cancel</Button>
            <Button type="button" variant="primary" onClick={() => void applyStatus()} disabled={busy || confirmTargets.length === 0}>{busy ? 'Saving…' : verb}</Button>
          </div>
        </Dialog>
      )}
    </div>
  );
}
