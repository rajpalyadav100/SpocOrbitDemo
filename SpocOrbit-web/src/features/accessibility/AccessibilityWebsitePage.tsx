import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { fetchWebsites } from '../websites/websitesSlice';
import { PageHeader } from '../../components/PageHeader';
import { Card } from '../../components/Card';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { toErrorMessage } from '../../api/client';
import { getA11yFindings, getA11ySummary, listA11yRules } from '../../api/a11yApi';
import { listPlans } from '../../api/plansApi';
import type { A11yFilters, A11yFindingsResponse, A11yRule, A11ySummary } from '../../types/a11y';
import { A11Y_COPY, a11yCheckedWith, a11yElementsCount, a11yPagesFailed } from './copy';
import {
  A11Y_PRINCIPLES, A11Y_REVIEW_TYPES, A11Y_SEVERITIES, A11Y_STATUSES, A11Y_WCAG_LEVELS,
  accessibilityIssuePath, accessibilityPagesPath, accessibilityPath, filtersToSearch, isGuid, parseFiltersFromSearch,
} from './lib/filters';
import { ruleWcagText, shortenUrlMiddle } from './lib/format';
import { problemsPath } from '../problems/lib/problemSearch';
import { A11yBreadcrumb, A11yDisclaimer, PageUrl, ReviewTypeChip, sevClass } from './components';

const SORTABLE: Array<{ key: string; label: string }> = [
  { key: 'severity', label: 'Severity' },
  { key: 'ruleCode', label: 'Issue' },
];
const SORTABLE_AFTER: Array<{ key: string; label: string }> = [
  { key: 'url', label: 'Page' },
  { key: 'elementCount', label: 'Elements' },
  { key: 'detectedAt', label: 'Detected' },
];

function httpStatus(e: unknown): number | undefined {
  return (e as { response?: { status?: number } })?.response?.status;
}

/** Overview + issue list for one website (DG-A11Y-001). Filters live in the URL. */
export function AccessibilityWebsitePage() {
  const { websiteId } = useParams();
  const dispatch = useAppDispatch();
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const websites = useAppSelector((s) => s.websites.items);
  const orgId = useAppSelector((s) => s.auth.user?.organizationId);

  const search = searchParams.toString();
  const filters = useMemo(() => parseFiltersFromSearch(new URLSearchParams(search)), [search]);

  const [summary, setSummary] = useState<A11ySummary | null>(null);
  const [rules, setRules] = useState<A11yRule[]>([]);
  const [data, setData] = useState<A11yFindingsResponse | null>(null);
  const [planNames, setPlanNames] = useState<string[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [notFound, setNotFound] = useState(false);
  const [retry, setRetry] = useState(0);
  const [urlInput, setUrlInput] = useState(filters.url ?? '');

  // The website may not exist in another organization: leave when the workspace changes.
  const initialOrg = useRef(orgId);
  useEffect(() => {
    if (initialOrg.current !== orgId) navigate('/websites', { replace: true });
  }, [orgId, navigate]);

  useEffect(() => {
    void dispatch(fetchWebsites());
  }, [dispatch]);

  useEffect(() => {
    listA11yRules().then(setRules).catch(() => setRules([]));
  }, []);

  useEffect(() => {
    if (!isGuid(websiteId)) return;
    setLoading(true);
    setError(null);
    getA11ySummary(websiteId, filters.crawlJobId)
      .then(setSummary)
      .catch((e) => {
        if (httpStatus(e) === 404) setNotFound(true);
        else setError(toErrorMessage(e));
        setLoading(false);
      });
  }, [websiteId, filters.crawlJobId, retry]);

  const listReady = !!summary && summary.entitlement.enabled && summary.crawlJobId !== null;
  const findingsKey = `${search}|${summary?.crawlJobId ?? ''}`;
  useEffect(() => {
    if (!isGuid(websiteId) || !summary) return;
    if (!listReady) {
      setLoading(false);
      return;
    }
    setLoading(true);
    getA11yFindings(websiteId, { ...filters, crawlJobId: filters.crawlJobId ?? summary.crawlJobId ?? undefined })
      .then((r) => { setData(r); setError(null); })
      .catch((e) => setError(toErrorMessage(e)))
      .finally(() => setLoading(false));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [websiteId, listReady, findingsKey, retry]);

  // Upgrade CTA: plan names come from the plan catalogue, never hard-coded.
  const notEntitled = !!summary && !summary.entitlement.enabled;
  useEffect(() => {
    if (!notEntitled) return;
    listPlans()
      .then((plans) =>
        setPlanNames(plans.filter((p) => p.isActive && p.features.some((f) => f.featureCode === 'accessibility_scan' && f.isEnabled)).map((p) => p.name)))
      .catch(() => setPlanNames([]));
  }, [notEntitled]);

  const update = useCallback(
    (patch: A11yFilters) => {
      const next: A11yFilters = { ...filters, page: 1, ...patch };
      setSearchParams(filtersToSearch(next));
    },
    [filters, setSearchParams],
  );

  // Page-URL text filter: debounced, min 2 chars.
  useEffect(() => {
    const trimmed = urlInput.trim();
    const handle = setTimeout(() => {
      const next = trimmed.length >= 2 ? trimmed : undefined;
      if (next !== filters.url) update({ url: next });
    }, 300);
    return () => clearTimeout(handle);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [urlInput]);

  if (!isGuid(websiteId) || notFound) {
    return (
      <>
        <PageHeader eyebrow="Monitoring" title="Accessibility" />
        <Card>
          <div className="so-empty">
            <div className="so-empty__title">Not found</div>
            <div className="so-text-muted">{A11Y_COPY.notFound}</div>
            <Link to="/websites">Back to websites</Link>
          </div>
        </Card>
      </>
    );
  }

  const websiteName = websites.find((w) => w.id === websiteId)?.name;
  const rulesByCode = new Map(rules.map((r) => [r.ruleCode, r]));
  const findings = data?.findings ?? [];
  const activeFilters = [filters.severity, filters.reviewType, filters.wcagLevel, filters.principle, filters.ruleCode, filters.status, filters.url].filter(Boolean) as string[];
  const hasFilters = activeFilters.length > 0;
  const page = data?.page ?? 1;
  const pageSize = data?.pageSize ?? 25;
  const total = data?.totalCount ?? 0;
  const from = total === 0 ? 0 : (page - 1) * pageSize + 1;
  const to = Math.min(page * pageSize, total);
  const totalPages = Math.max(Math.ceil(total / pageSize), 1);
  const announce = `Showing ${total} issue${total === 1 ? '' : 's'}${hasFilters ? `, filtered by ${activeFilters.join(', ')}` : ''}`;

  const sortState = (key: string): 'ascending' | 'descending' | 'none' =>
    filters.sort === key ? 'ascending' : filters.sort === `-${key}` ? 'descending' : 'none';
  const toggleSort = (key: string) => update({ sort: filters.sort === key ? `-${key}` : key });
  const sortHeader = (s: { key: string; label: string }) => (
    <th scope="col" key={s.key} aria-sort={sortState(s.key)}>
      <button type="button" className="so-a11y-sortbtn" onClick={() => toggleSort(s.key)}>{s.label}</button>
    </th>
  );
  const link = (patch: A11yFilters) => `?${filtersToSearch({ ...patch, crawlJobId: filters.crawlJobId }).toString()}`;

  return (
    <>
      <A11yBreadcrumb websiteId={websiteId} websiteName={websiteName} />
      <PageHeader
        eyebrow="Monitoring"
        title="Accessibility"
        description="Automated accessibility issues found by axe-core during crawls."
      />

      <p><Link to={problemsPath({ websiteId: [websiteId], category: ['Accessibility'] })}>Open in Problems</Link></p>

      <A11yDisclaimer text={summary?.disclaimer} />

      {error && (
        <Alert variant="error">
          {error} <Button type="button" onClick={() => setRetry((n) => n + 1)}>Try again</Button>
        </Alert>
      )}
      {loading && !summary && <p className="so-text-muted">Loading accessibility results…</p>}

      {summary && notEntitled && (
        <Card>
          <div className="so-empty">
            <div className="so-empty__title">{A11Y_COPY.notEntitled}</div>
            <div className="so-text-muted">
              {planNames.length > 0 ? `Accessibility checks are included in ${planNames.join(' and ')}.` : 'Upgrade your plan to turn them on.'}
            </div>
            <Link to="/billing">View plans</Link>
          </div>
        </Card>
      )}

      {summary && !notEntitled && summary.crawlJobId === null && (
        <Card>
          <div className="so-empty">
            <div className="so-empty__title">{A11Y_COPY.noScan}</div>
          </div>
        </Card>
      )}

      {summary && listReady && (
        <>
          <p className="so-text-muted so-small">
            {summary.scannedAtUtc ? `Last scanned ${new Date(summary.scannedAtUtc).toLocaleString()}. ` : ''}
            {summary.axeVersion ? a11yCheckedWith(summary.axeVersion) : ''}
          </p>

          <div className="so-summary-cards" role="group" aria-label="Accessibility summary">
            <Card className="so-summary-card">
              <div className="so-summary-card__value">{summary.automatedIssueCount}</div>
              <div className="so-summary-card__label">{A11Y_COPY.automated}</div>
              <div className="so-summary-card__label">{a11yElementsCount(summary.affectedElementCount)}</div>
            </Card>
            <Card className="so-summary-card">
              <div className="so-summary-card__value">{summary.needsReviewCount}</div>
              <div className="so-summary-card__label">{A11Y_COPY.needsReview}</div>
              <div className="so-summary-card__label">{A11Y_COPY.needsReviewHelp}</div>
              <Link to={link({ reviewType: 'NeedsReview' })}>Show items to review</Link>
            </Card>
            <Card className="so-summary-card">
              <div className="so-summary-card__value">{summary.pagesScanned}</div>
              <div className="so-summary-card__label">{A11Y_COPY.pagesChecked}</div>
              {summary.pagesFailed > 0 && (
                <div className="so-summary-card__label">
                  {a11yPagesFailed(summary.pagesFailed)} — <Link to={`${accessibilityPagesPath(websiteId)}?status=Failed`}>View</Link>
                </div>
              )}
            </Card>
            <Card className="so-summary-card">
              <div className="so-summary-card__label">By severity</div>
              <ul className="so-a11y-plainlist">
                {A11Y_SEVERITIES.map((s) => (
                  <li key={s}><Link to={link({ severity: s })}>{s}: {summary.bySeverity[s] ?? 0}</Link></li>
                ))}
              </ul>
            </Card>
          </div>

          {summary.automatedIssueCount === 0 && <Alert variant="info">{A11Y_COPY.zero}</Alert>}

          <Card>
            <h3 className="so-card__title">Breakdown</h3>
            <div className="so-table-scroll">
              <table className="so-table so-a11y-breakdown">
                <caption className="visually-hidden">Automated issues by WCAG principle and level</caption>
                <thead>
                  <tr><th scope="col">Group</th><th scope="col">Issues</th><th scope="col"><span className="visually-hidden">Share</span></th></tr>
                </thead>
                <tbody>
                  {Object.entries(summary.byPrinciple).map(([k, n]) => (
                    <tr key={`p-${k}`}>
                      <td>{k === 'BestPractice' ? <Link to={link({ wcagLevel: 'BestPractice' })}>Best practice</Link> : <Link to={link({ principle: k as never })}>{k}</Link>}</td>
                      <td>{n}</td>
                      <td aria-hidden="true"><span className="so-a11y-bar" style={{ width: `${summary.automatedIssueCount ? Math.round((n / summary.automatedIssueCount) * 100) : 0}%` }} /></td>
                    </tr>
                  ))}
                  {Object.entries(summary.byWcagLevel).filter(([k]) => k !== 'BestPractice').map(([k, n]) => (
                    <tr key={`l-${k}`}>
                      <td><Link to={link({ wcagLevel: k as never })}>Level {k}</Link></td>
                      <td>{n}</td>
                      <td aria-hidden="true"><span className="so-a11y-bar" style={{ width: `${summary.automatedIssueCount ? Math.round((n / summary.automatedIssueCount) * 100) : 0}%` }} /></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            {summary.topRules.length > 0 && (
              <>
                <h4 className="so-card__title">Top rules</h4>
                <ul className="so-list">
                  {summary.topRules.slice(0, 5).map((r) => (
                    <li key={r.ruleCode}>
                      <Link to={link({ ruleCode: r.ruleCode })}>{r.title}</Link> — {r.findingCount} issue{r.findingCount === 1 ? '' : 's'}, {a11yElementsCount(r.elementCount)}
                    </li>
                  ))}
                </ul>
              </>
            )}
          </Card>

          <Card>
            <h3 className="so-card__title">Issues</h3>
            <div className="so-seo-filters">
              <label className="so-field-inline">
                <span>Severity</span>
                <select value={filters.severity ?? ''} onChange={(e) => update({ severity: (e.target.value || undefined) as never })}>
                  <option value="">All</option>
                  {A11Y_SEVERITIES.map((s) => <option key={s} value={s}>{s}</option>)}
                </select>
              </label>
              <label className="so-field-inline">
                <span>Review type</span>
                <select value={filters.reviewType ?? ''} onChange={(e) => update({ reviewType: (e.target.value || undefined) as never })}>
                  <option value="">All</option>
                  {A11Y_REVIEW_TYPES.map((s) => <option key={s} value={s}>{s === 'NeedsReview' ? 'Needs review' : s}</option>)}
                </select>
              </label>
              <label className="so-field-inline">
                <span>WCAG level</span>
                <select value={filters.wcagLevel ?? ''} onChange={(e) => update({ wcagLevel: (e.target.value || undefined) as never })}>
                  <option value="">All</option>
                  {A11Y_WCAG_LEVELS.map((s) => <option key={s} value={s}>{s === 'BestPractice' ? 'Best practice' : s}</option>)}
                </select>
              </label>
              <label className="so-field-inline">
                <span>Principle</span>
                <select value={filters.principle ?? ''} onChange={(e) => update({ principle: (e.target.value || undefined) as never })}>
                  <option value="">All</option>
                  {A11Y_PRINCIPLES.map((s) => <option key={s} value={s}>{s}</option>)}
                </select>
              </label>
              <label className="so-field-inline">
                <span>Rule</span>
                <select value={filters.ruleCode ?? ''} onChange={(e) => update({ ruleCode: e.target.value || undefined })}>
                  <option value="">All</option>
                  {rules.map((r) => <option key={r.ruleCode} value={r.ruleCode}>{r.title}</option>)}
                </select>
              </label>
              <label className="so-field-inline">
                <span>Status</span>
                <select value={filters.status ?? ''} onChange={(e) => update({ status: (e.target.value || undefined) as never })}>
                  <option value="">All</option>
                  {A11Y_STATUSES.map((s) => <option key={s} value={s}>{s}</option>)}
                </select>
              </label>
              <label className="so-field-inline so-field-inline--grow">
                <span>Page URL contains</span>
                <input type="search" value={urlInput} onChange={(e) => setUrlInput(e.target.value)} />
              </label>
              {hasFilters && (
                <Button type="button" onClick={() => { setUrlInput(''); setSearchParams(filtersToSearch({ crawlJobId: filters.crawlJobId })); }}>
                  Clear all
                </Button>
              )}
            </div>
            <p className="visually-hidden" role="status" aria-live="polite">{loading ? '' : announce}</p>

            {loading && <p className="so-text-muted mb-0">Loading issues…</p>}
            {!loading && !error && findings.length === 0 && (
              <div className="so-empty">
                <div className="so-empty__title">{A11Y_COPY.emptyFilters}</div>
                {hasFilters && (
                  <Button type="button" onClick={() => { setUrlInput(''); setSearchParams(filtersToSearch({ crawlJobId: filters.crawlJobId })); }}>
                    Clear filters
                  </Button>
                )}
              </div>
            )}

            {findings.length > 0 && (
              <>
                <div className="so-table-scroll">
                  <table className="so-table so-a11y-table" aria-label="Accessibility issues">
                    <caption className="visually-hidden">Automated accessibility issues for the selected scan</caption>
                    <thead>
                      <tr>
                        {SORTABLE.map(sortHeader)}
                        <th scope="col">WCAG</th>
                        {SORTABLE_AFTER.slice(0, 2).map(sortHeader)}
                        <th scope="col">Status</th>
                        {sortHeader(SORTABLE_AFTER[2])}
                      </tr>
                    </thead>
                    <tbody>
                      {findings.map((f) => {
                        const rule = rulesByCode.get(f.platformRuleCode);
                        const title = rule?.title ?? f.platformRuleCode;
                        return (
                          <tr key={f.id}>
                            <td data-label="Severity"><span className={sevClass(f.severity)}>{f.severity}</span></td>
                            <td data-label="Issue">
                              <Link to={accessibilityIssuePath(websiteId, f.id)} state={{ from: `${accessibilityPath(websiteId)}${search ? `?${search}` : ''}` }} className="so-finding__link">
                                {title}
                              </Link>{' '}
                              <ReviewTypeChip reviewType={f.reviewType} />
                              {rule?.isBestPractice && <span className="so-badge so-status">Best practice</span>}
                            </td>
                            <td data-label="WCAG">{ruleWcagText(rule)}</td>
                            <td data-label="Page" className="so-table__url"><PageUrl url={f.url} short={shortenUrlMiddle(f.url)} /></td>
                            <td data-label="Elements">{f.elementCount}</td>
                            <td data-label="Status">{f.status}</td>
                            <td data-label="Detected">{new Date(f.firstSeenAt).toLocaleDateString()}</td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
                <nav className="so-pagination" aria-label="Accessibility issues pagination">
                  <span className="so-text-muted so-small">{from}–{to} of {total}</span>
                  <div className="so-pagination__buttons">
                    <Button type="button" disabled={page <= 1} onClick={() => update({ page: page - 1 })} aria-label="Previous page">← Previous</Button>
                    <Button type="button" disabled={page >= totalPages} onClick={() => update({ page: page + 1 })} aria-label="Next page">Next →</Button>
                  </div>
                </nav>
              </>
            )}
          </Card>
        </>
      )}
    </>
  );
}
