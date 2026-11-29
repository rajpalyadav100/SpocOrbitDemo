import { Link } from 'react-router-dom';
import { Plus } from '../../../components/icons';
import { getOnPageReportConfiguration, getOnPageReportOverview, listOnPageReportTypes, listOnPageReports } from '../../../api/onPageReportApi';
import type { OprListParams, OprReport } from '../../../types/onPageReport';
import { useSelectedWebsite } from '../hooks';
import { ONPAGE_PATH, formatDateTime, withWebsite } from '../lib';
import { OnPageHeader } from '../components/OnPageHeader';
import { WebsiteGate } from '../components/WebsiteGate';
import { WebsiteSelector } from '../components/WebsiteSelector';
import { MdTable } from '../metadata/MdTable';
import { useRequest } from '../pageFacts/hooks';
import { useUrlState } from '../auditMonitoring/hooks';
import { Kpi } from '../auditMonitoring/Bits';
import { RANGES, auditCode, oneOf, rangeDays, toApiSort } from '../auditMonitoring/lib';
import { ReportStatusBadge } from './Bits';
import { FORMAT_LABEL, STATUSES, exportsPath, newReportPath, reportPath } from './lib';

const SORT_FIELDS = ['name', 'requested', 'completed', 'status', 'type'];
const rangeOptions = RANGES.map((r) => ({ value: r.value, label: r.label }));

/**
 * FE-ON-014-F1.8: On-Page SEO report history. Search, filters, sort and paging are server-side and held in the URL.
 * Report types come from the server; Create Report is offered only when the server says the caller may generate.
 */
export function OnPageReportsPage() {
  const { websites, status, error, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const { params, update } = useUrlState();
  const types = useRequest('opr-types', (signal) => listOnPageReportTypes(signal));
  const config = useRequest('opr-config', (signal) => getOnPageReportConfiguration(signal));
  const range = rangeDays(params.get('range'));
  const overview = useRequest(websiteId ? `opr-overview|${websiteId}|${range ?? ''}` : null, (signal) => getOnPageReportOverview({ websiteId, rangeDays: range }, signal));
  // Options without a value would collide on the filter's React key, so they are dropped.
  const typeOptions = (types.data ?? []).filter((t) => t.type).map((t) => ({ value: t.type, label: t.name }));
  const typeLabel = (key: string) => typeOptions.find((t) => t.value === key)?.label ?? key;

  const listFilters = {
    websiteId,
    search: params.get('q')?.trim() || undefined,
    status: oneOf(params.get('status'), STATUSES),
    reportType: oneOf(params.get('type'), typeOptions.map((t) => t.value)),
    rangeDays: rangeDays(params.get('range')),
    ...toApiSort(params.get('sort') ?? undefined, SORT_FIELDS),
  };

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-am">
      <OnPageHeader
        websiteId={websiteId}
        title="On-Page Reports"
        description="Generate, view and export comprehensive On-Page SEO audit reports."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Reports' }]}
      />
      <WebsiteGate status={status} error={error} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              <div className="so-onpage__actions">
                <Link to={exportsPath(website.id)} className="btn so-btn so-onpage__btn">Export history</Link>
                {config.data?.entitled && <Link to={newReportPath(website.id)} className="btn so-btn so-btn-primary so-onpage__btn"><Plus size={16} />Create Report</Link>}
              </div>
            </div>
            {overview.data && (
              <div className="so-am__metrics so-am__metrics--5" aria-label="Report overview">
                <Kpi label="Total reports" value={String(overview.data.totalReports)} />
                <Kpi label="Completed" value={String(overview.data.completed)} />
                <Kpi label="In progress" value={String(overview.data.inProgress)} />
                <Kpi label="Failed" value={String(overview.data.failed)} />
                <Kpi label="Downloads" value={String(overview.data.downloads)} />
              </div>
            )}
            <MdTable<OprReport, OprListParams>
              name="Reports" noun="reports" scope={website.id} params={params} update={update}
              searchLabel="Search reports" searchPlaceholder="Search by report name..."
              emptyTitle="No reports yet" emptyText={config.data?.entitled ? 'Select Create Report to generate your first On-Page SEO report.' : 'No On-Page SEO report has been generated for this website.'}
              listFilters={listFilters}
              filters={[
                { param: 'type', label: 'Report type', options: typeOptions },
                { param: 'status', label: 'Status', options: STATUSES.map((s) => ({ value: s, label: s })) },
                { param: 'range', label: 'Date', options: rangeOptions },
              ]}
              rowKey={(r) => r.id}
              load={(p, signal) => listOnPageReports(p, signal)}
              columns={[
                { header: 'Report Name', sortKey: 'name', cell: (r) => <Link to={reportPath(r.id, website.id)}>{r.name}</Link> },
                { header: 'Type', sortKey: 'type', cell: (r) => typeLabel(r.reportType) },
                { header: 'Audit Run', cell: (r) => <span title={r.auditRunId}>{auditCode(r.auditRunId)}</span> },
                { header: 'Format', cell: (r) => FORMAT_LABEL[r.format] ?? r.format },
                { header: 'Status', sortKey: 'status', cell: (r) => <ReportStatusBadge status={r.status} /> },
                { header: 'Requested', sortKey: 'requested', cell: (r) => formatDateTime(r.requestedAt) },
                { header: 'Completed', sortKey: 'completed', cell: (r) => formatDateTime(r.completedAt) },
                { header: 'Requested by', cell: (r) => r.requestedByName ?? 'Unknown' },
                { header: 'Actions', cell: (r) => <Link to={reportPath(r.id, website.id)} aria-label={`View report ${r.name}`}>View</Link> },
              ]}
            />
          </div>
        )}
      </WebsiteGate>
    </div>
  );
}
