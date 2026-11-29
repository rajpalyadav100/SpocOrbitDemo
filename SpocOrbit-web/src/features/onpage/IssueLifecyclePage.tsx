import { Link } from 'react-router-dom';
import { Button } from '../../components/Button';
import { RefreshCw } from '../../components/icons';
import { listIssueLifecycle } from '../../api/auditMonitoringApi';
import type { AmLifecycleItem, AmLifecycleParams } from '../../types/auditMonitoring';
import { useSelectedWebsite } from './hooks';
import { useRequest } from './pageFacts/hooks';
import { ONPAGE_PATH, formatDateTime, formatNumber, pagePath, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { Chip, MdTable, UrlCell } from './metadata/MdTable';
import { AuditMonitoringNav, LifecycleBadge } from './auditMonitoring/Bits';
import { useUrlState } from './auditMonitoring/hooks';
import {
  CLASSIFICATIONS, LIFECYCLE_CATEGORIES, LIFECYCLE_SEVERITIES, LIFECYCLE_SORT_FIELDS, RANGES, lifecycleDetailPath, oneOf, rangeDays, REVIEW_STATUSES,
  reviewOptions, reviewStatusLabel, spacedCategory, toApiSort,
} from './auditMonitoring/lib';
import type { AmLifecycleSort } from '../../types/auditMonitoring';

/** One backend count per tab: a page of size 1 per classification, read from `totalCount`. */
async function loadCounts(websiteId: string, signal: AbortSignal): Promise<Record<string, number>> {
  const keys = ['All', ...CLASSIFICATIONS];
  const results = await Promise.all(keys.map((k) => listIssueLifecycle(websiteId, { pageNumber: 1, pageSize: 1, classification: k === 'All' ? undefined : k }, signal)));
  return Object.fromEntries(keys.map((k, i) => [k, results[i].totalCount]));
}

/**
 * FE-ON-013-F1.6: Issue Lifecycle dashboard. Classification is automatic and read-only here; only the user review status can change,
 * and that happens on the issue detail page. Design gap 6: severity, category and last-detected range filters and server-side sorting
 * (Rule, First Seen, Last Seen, Classification, Severity), all held in the URL.
 */
export function IssueLifecyclePage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const { params, update } = useUrlState();
  const counts = useRequest(websiteId ? `${websiteId}|lifecycle-counts` : null, (signal) => loadCounts(websiteId!, signal));
  const active = oneOf(params.get('classification'), CLASSIFICATIONS);
  const countOf = (k: string) => (counts.data ? formatNumber(counts.data[k] ?? 0) : '—');
  const sort = toApiSort(params.get('sort') ?? undefined, LIFECYCLE_SORT_FIELDS);
  const listFilters = {
    search: params.get('q')?.trim() || undefined, classification: active, reviewStatus: oneOf(params.get('review'), REVIEW_STATUSES),
    severity: oneOf(params.get('severity'), LIFECYCLE_SEVERITIES), category: oneOf(params.get('category'), LIFECYCLE_CATEGORIES),
    rangeDays: rangeDays(params.get('range')), sortBy: sort.sortBy as AmLifecycleSort | undefined, sortDirection: sort.sortDirection,
  };

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-am">
      <OnPageHeader
        websiteId={websiteId}
        title="Issue Lifecycle"
        description="Track issue status over time: New, Resolved, Persistent and Regressed."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Issue Lifecycle' }]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <AuditMonitoringNav websiteId={website.id} />
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={() => update({ q: undefined, classification: undefined, review: undefined, severity: undefined, category: undefined, range: undefined, sort: undefined, page: undefined })}><RefreshCw size={16} />Clear all filters</Button>
              </div>
            </div>
            {counts.error && <div className="so-am__warn" role="status">Issue counts are unavailable. {counts.error}</div>}
            <div className="so-am__classtabs" role="group" aria-label="Filter by classification">
              {['All', ...CLASSIFICATIONS].map((k) => (
                <button key={k} type="button" className="so-am__classtab" aria-pressed={k === 'All' ? !active : active === k} onClick={() => update({ classification: k === 'All' ? undefined : k, page: undefined })}>
                  {k} ({countOf(k)})
                </button>
              ))}
            </div>
            <MdTable<AmLifecycleItem, AmLifecycleParams>
              name="Issue lifecycle" noun="issues" scope={website.id} params={params} update={update}
              searchLabel="Search issues" searchPlaceholder="Search by rule code or URL..." emptyTitle={active ? `No ${active.toLowerCase()} issues` : 'No lifecycle history'} emptyText="No issues match this view yet. Run an audit to start tracking issues."
              listFilters={listFilters}
              filters={[
                { param: 'review', label: 'Review status', options: reviewOptions },
                { param: 'severity', label: 'Severity', options: LIFECYCLE_SEVERITIES.map((s) => ({ value: s, label: s })) },
                { param: 'category', label: 'Category', options: LIFECYCLE_CATEGORIES.map((c) => ({ value: c, label: spacedCategory(c) })) },
                { param: 'range', label: 'Last seen', options: RANGES.map((r) => ({ value: r.value, label: r.label })) },
              ]}
              rowKey={(r) => r.findingId}
              load={(p, signal) => listIssueLifecycle(website.id, p, signal)}
              columns={[
                { header: 'Rule', sortKey: 'ruleCode', cell: (r) => <strong>{r.ruleCode}</strong> },
                { header: 'Page URL', cell: (r) => (r.pageUrl ? <UrlCell url={r.pageUrl} path={pagePath(r.pageUrl)} /> : <span className="so-am__na">—</span>) },
                { header: 'Severity', sortKey: 'severity', cell: (r) => r.severity ?? <span className="so-am__na">—</span> },
                { header: 'Category', cell: (r) => (r.category ? spacedCategory(r.category) : <span className="so-am__na">—</span>) },
                { header: 'First Seen', sortKey: 'firstDetected', cell: (r) => formatDateTime(r.firstDetectedAt) },
                { header: 'Last Seen', sortKey: 'lastDetected', cell: (r) => formatDateTime(r.lastDetectedAt) },
                { header: 'Classification', sortKey: 'classification', cell: (r) => <LifecycleBadge value={r.classification} /> },
                { header: 'Review Status', cell: (r) => <Chip value={r.reviewStatus} label={reviewStatusLabel(r.reviewStatus)} /> },
                {
                  header: 'Actions',
                  cell: (r) => (
                    <span className="so-pf__actions">
                      <Link to={lifecycleDetailPath(r.findingId, website.id)} aria-label={`View details for ${r.ruleCode}`}>View Details</Link>
                      <Link to={`${lifecycleDetailPath(r.findingId, website.id)}#timeline`} aria-label={`View history for ${r.ruleCode}`}>View History</Link>
                    </span>
                  ),
                },
              ]}
            />
          </div>
        )}
      </WebsiteGate>
    </div>
  );
}
