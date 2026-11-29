import { Link } from 'react-router-dom';
import { Button } from '../../components/Button';
import { Eye, GitCompare, RefreshCw } from '../../components/icons';
import { exportAuditHistory, listAuditComparisons, listAuditHistory } from '../../api/auditMonitoringApi';
import type { AmComparisonListItem, AmHistoryItem, AmHistoryParams, AmPagedParams } from '../../types/auditMonitoring';
import { useSelectedWebsite } from './hooks';
import { ONPAGE_PATH, formatDateTime, formatNumber, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { MdTable } from './metadata/MdTable';
import { RecTabs } from './recommendations/RecTabs';
import { AuditMonitoringNav, AuditStatusBadge, CsvDownloadButton, Score } from './auditMonitoring/Bits';
import { useUrlState } from './auditMonitoring/hooks';
import { AUDIT_STATUSES, AUDIT_TYPES, RANGES, auditCode, comparePath, comparisonPath, isCompleted, oneOf, rangeDays, signed, snapshotPath, toApiSort, typeLabel } from './auditMonitoring/lib';

type HistoryTab = 'snapshots' | 'comparisons';
const TABS: ReadonlyArray<{ key: HistoryTab; label: string }> = [{ key: 'snapshots', label: 'Audit Snapshots' }, { key: 'comparisons', label: 'Comparison History' }];
const rangeOptions = RANGES.map((r) => ({ value: r.value, label: r.label }));
const SORT_FIELDS = ['created', 'completed', 'status', 'type', 'totalIssues', 'pages', 'score'];

/**
 * FE-ON-013-F1.2 / F1.8: Audit History (snapshots) with Comparison History as a second tab (no duplicate page).
 * Search, filters, sort and paging are server-side and held in the URL. The comparison list endpoint has no search or filters.
 * Design gap 6: Export CSV downloads the whole filtered snapshot list (not just the visible page) from the backend.
 */
export function AuditHistoryPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const { params, update } = useUrlState();
  const tabParam = params.get('tab');
  const tab: HistoryTab = tabParam === 'comparisons' ? 'comparisons' : 'snapshots';

  const historyFilters = {
    search: params.get('q')?.trim() || undefined, status: oneOf(params.get('status'), AUDIT_STATUSES), type: oneOf(params.get('type'), AUDIT_TYPES.map((t) => t.value)),
    rangeDays: rangeDays(params.get('range')), ...toApiSort(params.get('sort') ?? undefined, SORT_FIELDS),
  };

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-am">
      <OnPageHeader
        websiteId={websiteId}
        title="Audit History"
        description="View all audit snapshots, their status and key metrics."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Audit History' }]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <AuditMonitoringNav websiteId={website.id} />
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={() => update({ q: undefined, status: undefined, type: undefined, range: undefined, sort: undefined, page: undefined })}><RefreshCw size={16} />Clear all filters</Button>
                <Link to={comparePath(website.id)} className="btn so-btn so-onpage__btn"><GitCompare size={16} />Compare Audits</Link>
              </div>
            </div>
            <RecTabs label="Audit history sections" idPrefix="am-hist" tabs={TABS} active={tab} onSelect={(t) => update({ tab: t === 'snapshots' ? undefined : t })}>
              {tab === 'snapshots' ? (
                // Distinct keys: both tabs render MdTable in the same slot, and its kept-previous data must not reach the other tab's columns.
                <MdTable<AmHistoryItem, AmHistoryParams> key="snapshots"
                  name="Audit history" noun="audits" scope={website.id} params={params} update={update}
                  searchLabel="Search audits" searchPlaceholder="Search by audit name or ID..." emptyTitle="No audits found" emptyText="Run an audit to create the first snapshot."
                  listFilters={historyFilters}
                  filters={[
                    { param: 'status', label: 'Status', options: AUDIT_STATUSES.map((s) => ({ value: s, label: s })) },
                    { param: 'type', label: 'Type', options: AUDIT_TYPES.map((t) => ({ value: t.value, label: t.label })) },
                    { param: 'range', label: 'Date', options: rangeOptions },
                  ]}
                  rowKey={(r) => r.snapshotId}
                  load={(p, signal) => listAuditHistory(website.id, p, signal)}
                  trailing={<CsvDownloadButton label="Export CSV" run={() => exportAuditHistory(website.id, historyFilters)} />}
                  columns={[
                    { header: 'Audit ID', cell: (r) => <Link to={snapshotPath(r.snapshotId, website.id)} title={r.snapshotId}>{r.name || auditCode(r.snapshotId)}</Link> },
                    { header: 'Date', sortKey: 'completed', cell: (r) => formatDateTime(r.completedAt ?? r.startedAt ?? r.createdAt) },
                    { header: 'Type', sortKey: 'type', cell: (r) => typeLabel(r.auditType) },
                    { header: 'Pages Fetched', sortKey: 'pages', cell: (r) => formatNumber(r.pagesScanned) } /* FE-CRAWL-LIMIT-001: per audit */,
                    { header: 'Issues', sortKey: 'totalIssues', cell: (r) => formatNumber(r.totalIssues) },
                    { header: 'New', cell: (r) => formatNumber(r.newIssues) },
                    { header: 'Resolved', cell: (r) => formatNumber(r.resolvedIssues) },
                    { header: 'Regressed', cell: (r) => formatNumber(r.regressedIssues) },
                    { header: 'Score', sortKey: 'score', cell: (r) => <Score value={r.overallScore} /> },
                    { header: 'Status', sortKey: 'status', cell: (r) => <AuditStatusBadge status={r.auditStatus} /> },
                    {
                      header: 'Actions',
                      cell: (r) => (
                        <span className="so-pf__actions">
                          <Link to={snapshotPath(r.snapshotId, website.id)} className="so-pf__icon-link" aria-label={`View snapshot ${r.name || auditCode(r.snapshotId)}`}><Eye size={16} /></Link>
                          {isCompleted(r.auditStatus) && <Link to={comparePath(website.id, r.snapshotId)} className="so-pf__icon-link" aria-label={`Compare ${r.name || auditCode(r.snapshotId)} with another audit`}><GitCompare size={16} /></Link>}
                        </span>
                      ),
                    },
                  ]}
                />
              ) : (
                <MdTable<AmComparisonListItem, AmPagedParams> key="comparisons"
                  name="Comparison history" noun="comparisons" scope={website.id} params={params} update={update} noSearch
                  searchLabel="" searchPlaceholder="" emptyTitle="No comparison history" emptyText="Compare two audits to see changes here."
                  listFilters={{}}
                  filters={[]}
                  rowKey={(r) => r.id}
                  load={(p, signal) => listAuditComparisons(website.id, p, signal)}
                  columns={[
                    { header: 'Comparison ID', cell: (r) => <Link to={comparisonPath(r.id, website.id)} title={r.id}>{auditCode(r.id)}</Link> },
                    { header: 'Previous Audit', cell: (r) => <Link to={snapshotPath(r.fromSnapshotId, website.id)}>{auditCode(r.fromSnapshotId)}</Link> },
                    { header: 'Current Audit', cell: (r) => <Link to={snapshotPath(r.toSnapshotId, website.id)}>{auditCode(r.toSnapshotId)}</Link> },
                    { header: 'Comparison Date', cell: (r) => formatDateTime(r.createdAt) },
                    { header: 'Score Change', cell: (r) => (r.ruleSetVersionsDiffer ? <span className="so-am__na">Not comparable</span> : signed(r.scoreDelta)) },
                    { header: 'New', cell: (r) => formatNumber(r.new) },
                    { header: 'Resolved', cell: (r) => formatNumber(r.resolved) },
                    { header: 'Persistent', cell: (r) => formatNumber(r.persistent) },
                    { header: 'Regressed', cell: (r) => formatNumber(r.regressed) },
                    { header: 'Action', cell: (r) => <Link to={comparisonPath(r.id, website.id)} aria-label={`View comparison ${auditCode(r.id)}`}>View Comparison</Link> },
                  ]}
                />
              )}
            </RecTabs>
          </div>
        )}
      </WebsiteGate>
    </div>
  );
}
