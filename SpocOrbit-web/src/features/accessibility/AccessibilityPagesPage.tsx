import { useEffect, useMemo, useRef, useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { fetchWebsites } from '../websites/websitesSlice';
import { PageHeader } from '../../components/PageHeader';
import { Card } from '../../components/Card';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { toErrorMessage } from '../../api/client';
import { listA11yPages } from '../../api/a11yApi';
import type { A11yPageStatus, A11yScannedPagesResponse } from '../../types/a11y';
import { A11Y_COPY } from './copy';
import { accessibilityPath, isGuid } from './lib/filters';
import { durationText, pageReasonText } from './lib/format';
import { A11yBreadcrumb, A11yDisclaimer, PageUrl } from './components';

const STATUS_OPTIONS: Array<{ value: '' | A11yPageStatus; label: string }> = [
  { value: '', label: 'All' },
  { value: 'Scanned', label: 'Scanned' },
  { value: 'Failed', label: "Couldn't be checked" },
  { value: 'SkippedUnverified', label: 'Skipped: not verified' },
  { value: 'SkippedNotEntitled', label: 'Skipped: not in plan' },
  { value: 'SkippedNotHtml', label: 'Skipped: not HTML' },
  { value: 'SkippedPageError', label: 'Skipped: page error' },
  { value: 'SkippedDisabled', label: 'Skipped: turned off' },
];
const STATUS_VALUES = STATUS_OPTIONS.map((o) => o.value).filter(Boolean) as string[];

function statusLabel(s: string): string {
  return s === 'Scanned' ? '✓ Scanned' : s === 'Failed' ? '✗ Couldn\'t be checked' : `– ${s.replace('Skipped', 'Skipped: ')}`;
}

/** Scanned pages (DG-A11Y-001): which pages failed or were skipped, and why. */
export function AccessibilityPagesPage() {
  const { websiteId } = useParams();
  const dispatch = useAppDispatch();
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const websites = useAppSelector((s) => s.websites.items);
  const orgId = useAppSelector((s) => s.auth.user?.organizationId);

  const rawStatus = searchParams.get('status') ?? '';
  const status = STATUS_VALUES.includes(rawStatus) ? rawStatus : '';
  const crawlJobId = isGuid(searchParams.get('crawlJobId') ?? undefined) ? searchParams.get('crawlJobId')! : undefined;
  const pageNo = useMemo(() => Math.max(Number(searchParams.get('page')) || 1, 1), [searchParams]);

  const [data, setData] = useState<A11yScannedPagesResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [retry, setRetry] = useState(0);

  const initialOrg = useRef(orgId);
  useEffect(() => {
    if (initialOrg.current !== orgId) navigate('/websites', { replace: true });
  }, [orgId, navigate]);

  useEffect(() => {
    void dispatch(fetchWebsites());
  }, [dispatch]);

  useEffect(() => {
    if (!isGuid(websiteId)) return;
    setLoading(true);
    setError(null);
    listA11yPages(websiteId, { crawlJobId, status: status || undefined, page: pageNo })
      .then(setData)
      .catch((e) => setError(toErrorMessage(e)))
      .finally(() => setLoading(false));
  }, [websiteId, crawlJobId, status, pageNo, retry]);

  if (!isGuid(websiteId)) {
    return (
      <>
        <PageHeader eyebrow="Accessibility" title="Scanned pages" />
        <Card><div className="so-empty"><div className="so-empty__title">Not found</div><div className="so-text-muted">{A11Y_COPY.notFound}</div></div></Card>
      </>
    );
  }

  const setParams = (s: string, p: number) => {
    const next = new URLSearchParams();
    if (crawlJobId) next.set('crawlJobId', crawlJobId);
    if (s) next.set('status', s);
    if (p > 1) next.set('page', String(p));
    setSearchParams(next);
  };

  const items = data?.items ?? [];
  const total = data?.totalCount ?? 0;
  const size = data?.pageSize ?? 25;
  const from = total === 0 ? 0 : (pageNo - 1) * size + 1;
  const to = Math.min(pageNo * size, total);

  const reasonExtra = (s: A11yPageStatus) =>
    s === 'SkippedUnverified' ? <> <Link to="/websites">Verify this website</Link></>
      : s === 'SkippedNotEntitled' ? <> <Link to="/billing">View plans</Link></>
      : null;

  return (
    <>
      <A11yBreadcrumb
        websiteId={websiteId}
        websiteName={websites.find((w) => w.id === websiteId)?.name}
        trail={[{ to: accessibilityPath(websiteId), label: 'Accessibility' }, { label: 'Scanned pages' }]}
      />
      <PageHeader eyebrow="Accessibility" title="Scanned pages" description="Pages that were checked, couldn't be checked, or were skipped." />
      <A11yDisclaimer />

      <Card>
        <label className="so-field-inline">
          <span>Status</span>
          <select value={status} onChange={(e) => setParams(e.target.value, 1)}>
            {STATUS_OPTIONS.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
          </select>
        </label>

        {loading && <p className="so-text-muted mb-0">Loading pages…</p>}
        {error && (
          <Alert variant="error">
            {error} <Button type="button" onClick={() => setRetry((n) => n + 1)}>Try again</Button>
          </Alert>
        )}
        {!loading && !error && items.length === 0 && (
          <div className="so-empty">
            <div className="so-empty__title">No pages to show</div>
            <div className="so-text-muted">{A11Y_COPY.noScan}</div>
          </div>
        )}

        {items.length > 0 && (
          <>
            <div className="so-table-scroll">
              <table className="so-table so-a11y-table" aria-label="Scanned pages">
                <caption className="visually-hidden">Accessibility scan status for each page</caption>
                <thead>
                  <tr>
                    <th scope="col">Page</th>
                    <th scope="col">Status</th>
                    <th scope="col">Automated issues</th>
                    <th scope="col">Needs review</th>
                    <th scope="col">Time taken</th>
                    <th scope="col">Reason</th>
                  </tr>
                </thead>
                <tbody>
                  {items.map((p) => (
                    <tr key={p.crawlPageId}>
                      <td data-label="Page" className="so-table__url"><PageUrl url={p.url} /></td>
                      <td data-label="Status">{statusLabel(p.a11yStatus)}</td>
                      <td data-label="Automated issues">{p.automatedIssueCount}</td>
                      <td data-label="Needs review">{p.needsReviewCount}</td>
                      <td data-label="Time taken">{durationText(p.durationMs)}</td>
                      <td data-label="Reason">{pageReasonText(p.a11yStatus, p.errorCode)}{reasonExtra(p.a11yStatus)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <nav className="so-pagination" aria-label="Scanned pages pagination">
              <span className="so-text-muted so-small">{from}–{to} of {total}</span>
              <div className="so-pagination__buttons">
                <Button type="button" disabled={pageNo <= 1} onClick={() => setParams(status, pageNo - 1)} aria-label="Previous page">← Previous</Button>
                <Button type="button" disabled={to >= total} onClick={() => setParams(status, pageNo + 1)} aria-label="Next page">Next →</Button>
              </div>
            </nav>
          </>
        )}
      </Card>
    </>
  );
}
