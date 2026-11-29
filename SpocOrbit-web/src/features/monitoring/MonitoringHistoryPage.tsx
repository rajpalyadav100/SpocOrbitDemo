import { useEffect, useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { fetchWebsites } from '../websites/websitesSlice';
import { isGuid } from '../problems/lib/problemSearch';
import { PageHeader } from '../../components/PageHeader';
import { Card } from '../../components/Card';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Breadcrumbs } from '../../components/Breadcrumbs';
import { ArrowDown, ArrowUp, Check, CalendarClock, ChevronDown, CircleX, Eye, Globe, History, House, Layers, Plus, Search, Timer } from '../../components/icons';
import { FixPager } from '../fixes/components/FixCenterParts';
import { toErrorMessage } from '../../api/client';
import { getComparisonHistory, getComparisonDetail } from '../../api/comparisonsApi';
import type { ComparisonSummary, ComparisonDetail, ComparisonClassification } from '../../types/comparisons';
import { DASHBOARD_PATH } from '../../routes/paths';

const CLASSIFICATIONS: ComparisonClassification[] = ['New', 'Regressed', 'Resolved', 'Unchanged', 'Baseline'];

// FE-UI-013: client-side paging over the already-fetched arrays (the API has no paging params).
const HIST_PAGE_SIZES = [5, 10, 25, 50] as const;

function classBadgeClass(c: string): string {
  return `so-badge so-status so-status--${c.toLowerCase()}`;
}

export function MonitoringHistoryPage() {
  const dispatch = useAppDispatch();
  const websites = useAppSelector((s) => s.websites.items);

  const [websiteId, setWebsiteId] = useState('');
  const [history, setHistory] = useState<ComparisonSummary[] | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const [selectedComparisonId, setSelectedComparisonId] = useState<string | null>(null);
  const [classificationFilter, setClassificationFilter] = useState<ComparisonClassification | ''>('');
  const [detail, setDetail] = useState<ComparisonDetail | null>(null);
  const [detailLoading, setDetailLoading] = useState(false);
  const [detailError, setDetailError] = useState<string | null>(null);

  // FE-UI-013: UI-only state. The two pagers are independent of each other.
  const [dateAsc, setDateAsc] = useState(false);
  const [histPage, setHistPage] = useState(1);
  const [histSize, setHistSize] = useState(5);
  const [search, setSearch] = useState('');
  const [detPage, setDetPage] = useState(1);
  const [detSize, setDetSize] = useState(5);

  useEffect(() => {
    void dispatch(fetchWebsites());
  }, [dispatch]);

  // GAP-09: preselect ?websiteId when it is one of the user's websites; otherwise the first website.
  const [sp] = useSearchParams();
  const fromUrl = sp.get('websiteId');
  useEffect(() => {
    if (websiteId || websites.length === 0) return;
    const match = isGuid(fromUrl) ? websites.find((w) => w.id.toLowerCase() === fromUrl.toLowerCase()) : undefined;
    setWebsiteId((match ?? websites[0]).id);
  }, [websites, websiteId, fromUrl]);

  useEffect(() => {
    if (!websiteId) return;
    setLoading(true);
    setError(null);
    setSelectedComparisonId(null);
    setDetail(null);
    getComparisonHistory(websiteId)
      .then((h) => {
        setHistory(h);
        if (h.length > 0) setSelectedComparisonId(h[0].id);
      })
      .catch((e) => setError(toErrorMessage(e)))
      .finally(() => setLoading(false));
  }, [websiteId]);

  useEffect(() => {
    if (!websiteId || !selectedComparisonId) return;
    setDetailLoading(true);
    setDetailError(null);
    getComparisonDetail(websiteId, selectedComparisonId, classificationFilter || undefined)
      .then(setDetail)
      .catch((e) => setDetailError(toErrorMessage(e)))
      .finally(() => setDetailLoading(false));
  }, [websiteId, selectedComparisonId, classificationFilter]);

  useEffect(() => { setHistPage(1); }, [websiteId]);
  useEffect(() => { setDetPage(1); }, [websiteId, selectedComparisonId, classificationFilter, search]);

  const websiteOptions = useMemo(() => websites.map((w) => ({ id: w.id, label: w.name })), [websites]);
  const latest = history?.[0] ?? null;
  const selectedWebsite = websites.find((w) => w.id === websiteId) ?? null;

  // Default order is the API order (newest first); the Date header only toggles to oldest-first.
  const sortedHistory = useMemo(() => {
    if (!history) return [];
    return dateAsc ? [...history].sort((a, b) => new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime()) : history;
  }, [history, dateAsc]);
  const histLast = Math.max(1, Math.ceil(sortedHistory.length / histSize));
  const histCur = Math.min(histPage, histLast);
  const histRows = sortedHistory.slice((histCur - 1) * histSize, histCur * histSize);

  const detailItems = useMemo(() => {
    const items = detail?.items ?? [];
    const q = search.trim().toLowerCase();
    if (!q) return items;
    return items.filter((i) =>
      [i.ruleCode, i.source, i.source === 'Seo' ? 'SEO' : 'Accessibility', i.classification].some((v) => v.toLowerCase().includes(q)));
  }, [detail, search]);
  const detLast = Math.max(1, Math.ceil(detailItems.length / detSize));
  const detCur = Math.min(detPage, detLast);
  const detRows = detailItems.slice((detCur - 1) * detSize, detCur * detSize);


  return (
    <div className="so-hist">
      <div className="so-prob-crumbs">
        <House size={16} />
        <Breadcrumbs items={[{ label: 'Dashboard', to: DASHBOARD_PATH }, { label: 'Monitoring' }, { label: 'History' }]} />
      </div>
      <PageHeader
        icon={<Layers size={26} />}
        title="Baseline & Regression History"
        description="What changed between crawls — new, resolved, regressed, and unchanged problems."
      />

      <Card>
        <label className="so-field-inline so-hist__website">
          <span>Website</span>
          <span className="so-hist__wsel">
            <Globe size={18} className="so-hist__wsel-icon" aria-hidden="true" />
            <span className="so-hist__wsel-name">{selectedWebsite?.name ?? 'No websites'}</span>
            {selectedWebsite?.verificationStatus && (
              <span className={`so-hist__vpill so-hist__vpill--${selectedWebsite.verificationStatus.toLowerCase()}`}>
                {selectedWebsite.verificationStatus}
                {selectedWebsite.verificationStatus === 'Verified' ? <Check size={14} aria-hidden="true" />
                  : selectedWebsite.verificationStatus === 'Failed' ? <CircleX size={14} aria-hidden="true" />
                  : <Timer size={14} aria-hidden="true" />}
              </span>
            )}
            <ChevronDown size={18} className="so-hist__wsel-end" aria-hidden="true" />
            <select value={websiteId} onChange={(e) => setWebsiteId(e.target.value)}>
              {websiteOptions.length === 0 && <option value="">No websites</option>}
              {websiteOptions.map((w) => <option key={w.id} value={w.id}>{w.label}</option>)}
            </select>
          </span>
        </label>
      </Card>

      {loading && <Card><p className="so-text-muted mb-0">Loading history…</p></Card>}
      {error && <Alert variant="error">{error}</Alert>}

      {!loading && !error && history && history.length === 0 && (
        <Card>
          <div className="so-empty">
            <div className="so-empty__title">No comparisons yet</div>
            <div className="so-text-muted">Run a crawl on this website to establish a baseline.</div>
          </div>
        </Card>
      )}

      {latest && (
        <div className="so-summary-cards" role="group" aria-label="Latest comparison trend">
          {latest.isBaseline ? (
            <Card className="so-summary-card so-summary-card--new so-summary-card--full">
              <span className="so-hist-card__icon" aria-hidden="true"><Layers size={22} /></span>
              <div className="so-hist-card__body">
                <div className="so-summary-card__value">{latest.baselineCount}</div>
                <div className="so-summary-card__label">Baseline established — {latest.baselineCount} existing problem{latest.baselineCount === 1 ? '' : 's'} recorded, none flagged as new</div>
              </div>
            </Card>
          ) : (
            <>
              <Card className="so-summary-card so-summary-card--new">
                <span className="so-hist-card__icon" aria-hidden="true"><Plus size={22} /></span>
                <div className="so-hist-card__body">
                  <div className="so-summary-card__value">{latest.newCount}</div>
                  <div className="so-summary-card__label">New</div>
                </div>
              </Card>
              <Card className="so-summary-card so-summary-card--regressed">
                <span className="so-hist-card__icon" aria-hidden="true"><ArrowUp size={22} /></span>
                <div className="so-hist-card__body">
                  <div className="so-summary-card__value">{latest.regressedCount}</div>
                  <div className="so-summary-card__label">Regressed</div>
                </div>
              </Card>
              <Card className="so-summary-card so-summary-card--resolved">
                <span className="so-hist-card__icon" aria-hidden="true"><Check size={22} /></span>
                <div className="so-hist-card__body">
                  <div className="so-summary-card__value">{latest.resolvedCount}</div>
                  <div className="so-summary-card__label">Resolved</div>
                </div>
              </Card>
              <Card className="so-summary-card">
                <span className="so-hist-card__icon" aria-hidden="true"><Layers size={22} /></span>
                <div className="so-hist-card__body">
                  <div className="so-summary-card__value">{latest.unchangedCount}</div>
                  <div className="so-summary-card__label">Unchanged</div>
                </div>
              </Card>
            </>
          )}
        </div>
      )}

      {history && history.length > 0 && (
        <Card>
          <h3 className="so-card__title so-hist__title"><span className="so-hist__title-icon" aria-hidden="true"><History size={18} /></span>History</h3>
          <div className="so-table-scroll">
            <table className="so-table" aria-label="Comparison history">
              <thead>
                <tr>
                  <th scope="col" aria-sort={dateAsc ? 'ascending' : 'descending'}>
                    <button type="button" className="so-hist__sort" onClick={() => setDateAsc((v) => !v)}
                      aria-label={`Date, sorted ${dateAsc ? 'oldest' : 'newest'} first. Activate to reverse.`}>
                      Date {dateAsc ? <ArrowUp size={14} /> : <ArrowDown size={14} />}
                    </button>
                  </th>
                  <th scope="col">New</th>
                  <th scope="col">Regressed</th>
                  <th scope="col">Resolved</th>
                  <th scope="col">Unchanged</th>
                  <th scope="col"><span className="visually-hidden">Actions</span></th>
                </tr>
              </thead>
              <tbody>
                {histRows.map((h) => (
                  <tr key={h.id}>
                    <td><span className="so-hist__date"><CalendarClock size={16} aria-hidden="true" />{new Date(h.createdAt).toLocaleString()}</span></td>
                    <td>{h.isBaseline ? '—' : h.newCount}</td>
                    <td>{h.isBaseline ? '—' : h.regressedCount}</td>
                    <td>{h.isBaseline ? '—' : h.resolvedCount}</td>
                    <td>{h.isBaseline ? '—' : h.unchangedCount}</td>
                    <td className="so-hist__action">
                      <Button
                        variant={selectedComparisonId === h.id ? 'primary' : 'default'}
                        onClick={() => setSelectedComparisonId(h.id)}
                      >
                        <Eye size={14} aria-hidden="true" /> {h.isBaseline ? 'View baseline' : 'View details'}
                      </Button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <FixPager noun="history records" page={histCur} pageSize={histSize} totalCount={sortedHistory.length}
            onPage={setHistPage} pageSizes={HIST_PAGE_SIZES}
            onPageSize={(n) => { setHistSize(n); setHistPage(1); }} />
        </Card>
      )}

      {selectedComparisonId && (
        <Card>
          <h3 className="so-card__title so-hist__title"><span className="so-hist__title-icon" aria-hidden="true"><Layers size={18} /></span>Comparison detail</h3>
          <div className="so-seo-filters so-hist__filters">
            <label className="so-field-inline">
              <span>Classification</span>
              <select value={classificationFilter} onChange={(e) => setClassificationFilter(e.target.value as ComparisonClassification | '')}>
                <option value="">All</option>
                {CLASSIFICATIONS.map((c) => <option key={c} value={c}>{c}</option>)}
              </select>
            </label>
            <div className="so-hist__search">
              <Search size={16} className="so-hist__search-icon" aria-hidden="true" />
              <input type="search" className="form-control" value={search} onChange={(e) => setSearch(e.target.value)}
                placeholder="Search by rule, source or classification…" aria-label="Search comparison items" />
            </div>
            {detail && <p className="so-hist__total mb-0" role="status">Total: {detailItems.length} items</p>}
          </div>

          {detailLoading && <p className="so-text-muted mb-0">Loading…</p>}
          {detailError && <Alert variant="error">{detailError}</Alert>}

          {!detailLoading && detail && detailItems.length === 0 && (
            <p className="so-text-muted mb-0">Nothing matches this filter.</p>
          )}

          {!detailLoading && detail && detailItems.length > 0 && (
            <>
              <div className="so-table-scroll">
                <table className="so-table" aria-label="Comparison items">
                  <thead>
                    <tr>
                      <th scope="col">Classification</th>
                      <th scope="col">Source</th>
                      <th scope="col">Rule</th>
                    </tr>
                  </thead>
                  <tbody>
                    {detRows.map((item) => (
                      <tr key={`${item.source}-${item.findingId}`}>
                        <td>
                          <span className="so-hist__class">
                            <span className={`so-hist-dot so-hist-dot--${item.classification.toLowerCase()}`} aria-hidden="true" />
                            <span className={classBadgeClass(item.classification)}>{item.classification}</span>
                          </span>
                        </td>
                        <td className="so-text-muted">{item.source === 'Seo' ? 'SEO' : 'Accessibility'}</td>
                        <td>{item.ruleCode}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <FixPager noun="items" page={detCur} pageSize={detSize} totalCount={detailItems.length}
                onPage={setDetPage} pageSizes={HIST_PAGE_SIZES}
                onPageSize={(n) => { setDetSize(n); setDetPage(1); }} />
            </>
          )}
        </Card>
      )}
    </div>
  );
}
