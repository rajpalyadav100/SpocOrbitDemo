import { useCallback, useEffect, useMemo, useRef, useState, type MouseEvent } from 'react';
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { PageHeader } from '../../components/PageHeader';
import { Breadcrumbs } from '../../components/Breadcrumbs';
import { Download, Funnel, House, TriangleAlert } from '../../components/icons';
import { Dialog } from '../../components/Dialog';
import { showToast } from '../../components/Toast';
import { updateSeoFindingStatus } from '../../api/seoApi';
import { updateA11yFindingStatus } from '../../api/a11yApi';
import { isAdminRole } from '../onpage/auditSchedule/lib';
import { Card } from '../../components/Card';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { toErrorMessage } from '../../api/client';
import { getProblemOverview } from '../../api/problemsApi';
import type { Problem } from '../../types/problems';
import { PROBLEM_COPY, emptySearch } from './copy';
import {
  httpStatus, invalidateProblemCache, useMediaQuery, useProblemFilterOptions, useProblemList, useProblemOverview,
} from './hooks';
import {
  DEFAULT_PAGE_SIZE, PAGE_SIZES, SEARCH_MIN, hasActiveFilters, maxPage, parseProblemSearch, problemPath, toProblemSearch,
  type ProblemQuery,
} from './lib/problemSearch';
import { ProblemSummaryCards } from './components/ProblemSummaryCards';
import { ActiveFilterChips, FilterControls, ProblemFiltersDialog, ProblemSearchInput } from './components/ProblemFilters';
import { ProblemPagination, ProblemTable, rowKey } from './components/ProblemTable';
import { ActionMenu, type MenuItem } from './components/ActionMenu';
import { downloadCsv, problemsToCsv } from './lib/problemCsv';
import { DASHBOARD_PATH } from '../../routes/paths';

type StatusChange = 'Ignored' | 'Open';
// Same eligibility as SEO Issues - Findings: Ignore applies to Open problems, Reopen to Ignored ones.
const eligible = (items: Problem[], status: StatusChange) => items.filter((i) => (status === 'Ignored' ? i.status === 'Open' : i.status === 'Ignored'));

const PAGE_SIZE_KEY = 'spocorbit.problems.pageSize';

// Convenience only (no data in it); storage can be blocked, so every access is guarded.
function readPageSizePref(): number {
  try {
    const n = Number(window.localStorage.getItem(PAGE_SIZE_KEY));
    return (PAGE_SIZES as readonly number[]).includes(n) ? n : DEFAULT_PAGE_SIZE;
  } catch {
    return DEFAULT_PAGE_SIZE;
  }
}
function writePageSizePref(n: number): void {
  try {
    window.localStorage.setItem(PAGE_SIZE_KEY, String(n));
  } catch {
    /* ignore */
  }
}

/** State carried to the detail page so "Back to problems" restores filters, page and scroll. */
export interface ProblemListState {
  from?: string;
  restoreScroll?: number;
  siblings?: Array<{ source: string; id: string }>;
}

/** Problems dashboard (DG-PROB-001 FE). Filters live in the URL; cards and table share the same filters. */
export function ProblemDashboardPage() {
  const navigate = useNavigate();
  const location = useLocation();
  const [searchParams, setSearchParams] = useSearchParams();
  const orgId = useAppSelector((s) => s.auth.user?.organizationId);
  const canManage = isAdminRole(useAppSelector((s) => s.auth.user?.roles));

  const pref = readPageSizePref();
  const search = searchParams.toString();
  const query = useMemo(() => parseProblemSearch(new URLSearchParams(search), pref), [search, pref]);

  const [overviewReload, setOverviewReload] = useState(0);
  const overview = useProblemOverview(query, overviewReload);
  const list = useProblemList(query);
  const options = useProblemFilterOptions();
  const narrowFilters = useMediaQuery('(max-width: 1023px)');
  const narrowTable = useMediaQuery('(max-width: 767px)');

  const [qInput, setQInput] = useState(query.q);
  const [dialogOpen, setDialogOpen] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [latestScan, setLatestScan] = useState<string | null>(null);
  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set());
  const [confirm, setConfirm] = useState<{ status: StatusChange; items: Problem[] } | null>(null);
  const [busy, setBusy] = useState(false);
  const [outcome, setOutcome] = useState<{ ok: number; failed: number; message?: string } | null>(null);
  const searchRef = useRef<HTMLInputElement>(null);
  const captionRef = useRef<HTMLTableCaptionElement>(null);
  const focusCaption = useRef(false);
  const qInputRef = useRef(qInput);
  qInputRef.current = qInput;

  const update = useCallback(
    (patch: Partial<ProblemQuery>, replace = false) => {
      const next: ProblemQuery = { ...query, page: 1, ...patch };
      setSearchParams(toProblemSearch(next, readPageSizePref()), { replace });
    },
    [query, setSearchParams],
  );

  // Workspace switch: website ids from another organization would be invalid, so drop everything.
  const initialOrg = useRef(orgId);
  useEffect(() => {
    if (initialOrg.current === orgId) return;
    initialOrg.current = orgId;
    invalidateProblemCache();
    setQInput('');
    navigate('/problems', { replace: true });
  }, [orgId, navigate]);

  // Search: debounced 300 ms; under 2 characters nothing is sent (the field shows a hint).
  useEffect(() => {
    const trimmed = qInput.trim();
    if (trimmed === query.q || (trimmed.length > 0 && trimmed.length < SEARCH_MIN)) return;
    const handle = setTimeout(() => update({ q: trimmed }, true), 300);
    return () => clearTimeout(handle);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [qInput]);

  // Keep the box in step when the URL changes elsewhere (chip removed, Clear all, back/forward).
  useEffect(() => {
    const typed = qInputRef.current.trim();
    if (query.q !== typed && !(query.q === '' && typed.length > 0 && typed.length < SEARCH_MIN)) setQInput(query.q);
  }, [query.q]);

  // "/" focuses the search box.
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      const el = e.target as HTMLElement | null;
      if (e.key !== '/' || e.ctrlKey || e.metaKey || e.altKey) return;
      if (el && (el.tagName === 'INPUT' || el.tagName === 'TEXTAREA' || el.tagName === 'SELECT' || el.isContentEditable)) return;
      e.preventDefault();
      searchRef.current?.focus();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

  // Recover from the two 422s the API uses for stale links.
  const errorText = list.error ? toErrorMessage(list.error) : null;
  useEffect(() => {
    if (!errorText) return;
    if (errorText.includes('PROBLEMS.UNKNOWN_WEBSITE')) {
      setNotice(PROBLEM_COPY.staleFilters);
      update({ websiteId: [], page: query.page }, true);
    } else if (errorText.includes('PROBLEMS.OFFSET_TOO_LARGE')) {
      setNotice(PROBLEM_COPY.offsetTooLarge);
      update({ page: maxPage(Number.MAX_SAFE_INTEGER, query.pageSize) }, true);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [errorText]);
  const recovering = !!errorText && (errorText.includes('PROBLEMS.UNKNOWN_WEBSITE') || errorText.includes('PROBLEMS.OFFSET_TOO_LARGE'));

  // New scan results: poll the unfiltered summary and offer a refresh instead of re-sorting under the user.
  const loadedScan = overview.data?.lastScanCompletedAt ?? null;
  useEffect(() => {
    if (!loadedScan) return;
    const timer = window.setInterval(() => {
      getProblemOverview({}).then((o) => {
        if (o.lastScanCompletedAt && o.lastScanCompletedAt !== loadedScan) setLatestScan(o.lastScanCompletedAt);
      }).catch(() => undefined);
    }, 60_000);
    return () => window.clearInterval(timer);
  }, [loadedScan]);

  const refreshAll = () => {
    list.refresh();
    setOverviewReload((n) => n + 1);
    setLatestScan(null);
  };

  const data = list.data;
  const items = data?.page.items ?? [];
  const capped = !!data?.totalCountCapped;

  // Back from detail: restore scroll once, after the first data arrives.
  const restore = (location.state as ProblemListState | null)?.restoreScroll;
  const restored = useRef(false);
  useEffect(() => {
    if (restored.current || restore === undefined || !data) return;
    restored.current = true;
    window.scrollTo(0, restore);
  }, [restore, data]);

  // After a page change, focus moves to the table caption.
  useEffect(() => {
    if (focusCaption.current && data && !list.fetching) {
      focusCaption.current = false;
      captionRef.current?.focus();
    }
  }, [data, list.fetching]);

  const ruleTitles = useMemo(() => new Map((options?.rules ?? []).map((r) => [r.ruleCode, r.title])), [options]);

  const onSort = (key: string) => update({ sort: query.sort === key ? `-${key}` : key });
  const onPage = (n: number) => {
    focusCaption.current = true;
    update({ page: n });
  };
  const onPageSize = (n: number) => {
    writePageSizePref(n);
    setSearchParams(toProblemSearch({ ...query, pageSize: n, page: 1 }, n));
  };
  const onClearAll = () => {
    setQInput('');
    update({ websiteId: [], category: [], severity: [], change: [], status: [], ruleCode: [], reviewType: undefined, q: '' });
  };

  const go = (item: Problem) => {
    const state: ProblemListState = {
      from: `/problems${search ? `?${search}` : ''}`,
      restoreScroll: window.scrollY,
      siblings: items.map((p) => ({ source: p.source, id: p.id })),
    };
    navigate(problemPath(item.source, item.id), { state });
  };
  const onOpen = (item: Problem, e: MouseEvent) => {
    if (e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
    e.preventDefault();
    go(item);
  };

  // FE-ON-016: row selection, bulk status change and CSV export. No new endpoints: status uses the existing per-finding PATCH
  // (one request per problem, like SEO Issues - Findings) and the CSV is built from the rows already loaded.
  useEffect(() => {
    setSelected(new Set());
    setOutcome(null);
  }, [search]);
  const selectedItems = items.filter((p) => selected.has(rowKey(p)));
  const onToggle = (p: Problem) => setSelected((s) => { const n = new Set(s); const k = rowKey(p); if (n.has(k)) n.delete(k); else n.add(k); return n; });
  const onTogglePage = (all: boolean) => setSelected(all ? new Set(items.map(rowKey)) : new Set());

  const confirmTargets = confirm ? eligible(confirm.items, confirm.status) : [];
  const verb = confirm?.status === 'Ignored' ? 'Ignore' : 'Reopen';
  async function applyStatus() {
    if (!confirm || busy) return;
    setBusy(true);
    let ok = 0;
    const errors: string[] = [];
    for (const t of confirmTargets) {
      try {
        await (t.source === 'Accessibility' ? updateA11yFindingStatus : updateSeoFindingStatus)(t.websiteId, t.id, confirm.status);
        ok++;
      } catch (e) {
        errors.push(toErrorMessage(e));
      }
    }
    setBusy(false);
    setConfirm(null);
    setSelected(new Set());
    setOutcome({ ok, failed: errors.length, message: errors[0] });
    if (ok > 0) {
      showToast(`${ok} problem${ok === 1 ? '' : 's'} updated`);
      invalidateProblemCache();
      refreshAll();
    }
  }

  const titleOf = (p: Problem) => ruleTitles.get(p.ruleCode) ?? p.ruleCode;
  const bulkItems: MenuItem[] = [
    { label: 'Ignore selected', disabled: eligible(selectedItems, 'Ignored').length === 0, onSelect: () => setConfirm({ status: 'Ignored', items: selectedItems }) },
    { label: 'Reopen selected', disabled: eligible(selectedItems, 'Open').length === 0, onSelect: () => setConfirm({ status: 'Open', items: selectedItems }) },
  ];
  const exportItems: MenuItem[] = [
    { label: 'Export current page (CSV)', disabled: items.length === 0, onSelect: () => downloadCsv('spocorbit-problems.csv', problemsToCsv(items, titleOf)) },
    { label: 'Export selected (CSV)', disabled: selectedItems.length === 0, onSelect: () => downloadCsv('spocorbit-problems-selected.csv', problemsToCsv(selectedItems, titleOf)) },
  ];
  const menuItems = (p: Problem): MenuItem[] => [
    { label: 'View details', onSelect: () => go(p) },
    ...(p.url ? [
      { label: 'Open page in new tab', onSelect: () => { window.open(p.url, '_blank', 'noopener,noreferrer'); } },
      { label: 'Copy page URL', onSelect: () => { navigator.clipboard?.writeText(p.url).then(() => showToast('Page URL copied')).catch(() => undefined); } },
    ] : []),
    ...(canManage && p.status === 'Open' ? [{ label: 'Ignore', onSelect: () => setConfirm({ status: 'Ignored' as const, items: [p] }) }] : []),
    ...(canManage && p.status === 'Ignored' ? [{ label: 'Reopen', onSelect: () => setConfirm({ status: 'Open' as const, items: [p] }) }] : []),
  ];

  const o = overview.data;
  const totalWebsites = o ? o.websitesScanned + o.websitesNeverScanned : null;
  const noWebsites = totalWebsites === 0;
  const firstScan = totalWebsites !== null && totalWebsites > 0 && o?.websitesScanned === 0;
  const filtersCount = [query.websiteId, query.category, query.severity, query.change, query.status, query.ruleCode]
    .reduce((n, l) => n + l.length, query.reviewType ? 1 : 0);

  const status = httpStatus(list.error);
  const errorMessage = !errorText || recovering ? null : status === 503 ? PROBLEM_COPY.busy : errorText;
  const firstLoad = !data && list.fetching;

  return (
    <>
      <div className="so-prob-crumbs">
        <House size={16} />
        <Breadcrumbs items={[{ label: 'Dashboard', to: DASHBOARD_PATH }, { label: 'Monitoring' }, { label: PROBLEM_COPY.title }]} />
      </div>
      <PageHeader
        icon={<TriangleAlert size={26} />}
        title={PROBLEM_COPY.title}
        description="Every SEO and accessibility problem across your websites, in one place."
      />
      <button type="button" className="visually-hidden-focusable so-prob-skip" onClick={() => captionRef.current?.focus()}>Skip to results</button>

      {latestScan && (
        <Alert variant="info">
          {PROBLEM_COPY.newResults} <Button type="button" onClick={refreshAll}>Refresh</Button>
        </Alert>
      )}
      {notice && <Alert variant="info">{notice}</Alert>}

      <ProblemSummaryCards overview={o} loading={overview.loading} onApply={(patch) => update(patch)} />

      {noWebsites && (
        <Card>
          <div className="so-empty">
            <div className="so-empty__title">{PROBLEM_COPY.noWebsites}</div>
            <Link to="/websites" className="btn so-btn so-btn-primary">Add website</Link>
          </div>
        </Card>
      )}
      {firstScan && (
        <Card>
          <div className="so-empty">
            <div className="so-empty__title">{PROBLEM_COPY.firstScan}</div>
            <Link to="/websites" className="so-finding__link">View crawl status</Link>
          </div>
        </Card>
      )}

      {!noWebsites && !firstScan && (
        <div className="so-prob-layout">
          {!narrowFilters && (
            <nav aria-label="Problem filters" className="so-prob-side">
              <Card>
                <div className="so-prob-panelhead">
                  <h3 className="so-prob-panelhead__title"><Funnel size={18} /> Filters</h3>
                  <button type="button" className="so-prob-panelhead__clear" onClick={onClearAll}>Clear All</button>
                </div>
                <FilterControls query={query} options={options} idPrefix="panel" onChange={(p) => update(p)} />
              </Card>
            </nav>
          )}

          <div className="so-prob-main">
            <Card>
              {data && (
                <div className="so-prob-findings__head">
                  <h3 className="so-prob-findings__title">Findings ({data.page.totalCount.toLocaleString()}{capped ? '+' : ''})</h3>
                  <div className="so-prob-findings__tools">
                    {canManage && <ActionMenu label="Bulk Actions" items={bulkItems} disabled={busy} />}
                    <ActionMenu label="Export" variant="primary" icon={<Download size={16} />} items={exportItems} />
                  </div>
                </div>
              )}
              <div className="so-prob-toolbar">
                <ProblemSearchInput value={qInput} onChange={setQInput} inputRef={searchRef} />
                {narrowFilters && (
                  <Button type="button" onClick={() => setDialogOpen(true)}>Filters ({filtersCount})</Button>
                )}
                <div className="so-prob-selected">
                  <span role="status" aria-live="polite">{selected.size > 0 ? `${selected.size} selected` : ''}</span>
                  {selected.size > 0 && <button type="button" className="so-prob-panelhead__clear" onClick={() => setSelected(new Set())}>Clear selection</button>}
                </div>
              </div>
              <ActiveFilterChips query={query} options={options} onChange={(p) => update(p)} onClearAll={onClearAll} />
              {outcome && (
                <Alert variant={outcome.failed > 0 ? 'error' : 'success'}>
                  {outcome.failed === 0
                    ? `${outcome.ok} problem${outcome.ok === 1 ? '' : 's'} updated.`
                    : `${outcome.ok} updated, ${outcome.failed} failed. ${outcome.message ?? ''}`}
                </Alert>
              )}

              {list.fetching && <div className="so-prob-progress" role="progressbar" aria-label="Loading problems" />}
              {errorMessage && (
                <Alert variant="error">
                  {errorMessage} <Button type="button" onClick={refreshAll}>Try again</Button>
                </Alert>
              )}
              {firstLoad && (
                <div aria-busy="true">
                  {Array.from({ length: 10 }, (_, i) => <div key={i} className="so-skeleton so-prob-skeleton-row" />)}
                  <span className="visually-hidden">Loading problems…</span>
                </div>
              )}

              {data && items.length === 0 && !list.fetching && !errorMessage && (
                <div className="so-empty">
                  <div className="so-empty__title">
                    {query.q ? emptySearch(query.q) : hasActiveFilters(query) ? PROBLEM_COPY.emptyFilters : PROBLEM_COPY.none}
                  </div>
                  {hasActiveFilters(query) && <Button type="button" onClick={onClearAll}>Clear filters</Button>}
                </div>
              )}

              {data && items.length > 0 && (
                <>
                  <ProblemTable
                    items={items}
                    ruleTitles={ruleTitles}
                    sort={query.sort}
                    busy={list.fetching}
                    narrow={narrowTable}
                    captionRef={captionRef}
                    selected={selected}
                    onSort={onSort}
                    onOpen={onOpen}
                    onToggle={onToggle}
                    onTogglePage={onTogglePage}
                    menuItems={menuItems}
                  />
                  <ProblemPagination page={data.page} capped={capped} onPage={onPage} onPageSize={onPageSize} />
                </>
              )}
            </Card>
          </div>
        </div>
      )}

      {confirm && (
        <Dialog title={`${verb} ${confirmTargets.length} problem${confirmTargets.length === 1 ? '' : 's'}?`} onClose={() => !busy && setConfirm(null)}>
          <p>
            {confirm.status === 'Ignored'
              ? 'Ignored problems are treated as won\'t-fix. They reopen automatically if a later scan detects the issue again.'
              : 'These problems will be marked Open again.'}
          </p>
          {confirm.items.length > confirmTargets.length && (
            <p className="so-text-muted">{confirm.items.length - confirmTargets.length} selected problem(s) cannot be changed this way and will be skipped.</p>
          )}
          <div className="so-dialog__foot">
            <Button type="button" onClick={() => setConfirm(null)} disabled={busy}>Cancel</Button>
            <Button type="button" variant="primary" onClick={() => void applyStatus()} disabled={busy || confirmTargets.length === 0}>{busy ? 'Saving…' : verb}</Button>
          </div>
        </Dialog>
      )}

      {dialogOpen && narrowFilters && (
        <ProblemFiltersDialog
          query={query}
          options={options}
          onClose={() => setDialogOpen(false)}
          onApply={(draft) => {
            setDialogOpen(false);
            update({ ...draft, page: 1 });
          }}
        />
      )}
    </>
  );
}
