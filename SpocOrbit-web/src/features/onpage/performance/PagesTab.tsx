import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Download } from '../../../components/icons';
import { showToast } from '../../../components/Toast';
import { exportPerformancePages, listPerformancePages } from '../../../api/performanceApi';
import { formatDateTime, pagePath } from '../lib';
import { saveBlob } from '../metadata/lib';
import { FactsPagination, FilterSelect, SearchBox } from '../pageFacts/Controls';
import { useRequest } from '../pageFacts/hooks';
import { MeasurementBadge, MetricCell, PerfEmpty, PerfSkeleton } from './PerfBits';
import {
  PERF_DEVICES, PERF_MEASUREMENTS, PERF_PAGE_SIZES, PERF_RATINGS, PERF_CWV, RATING_LABEL, performanceDetailPath, perfErrorMessage, perfPageFiltersFromUrl,
  perfPageNumber, perfPageSize, type PerfTabProps,
} from './lib';

// FE-ON-012-F1.2: Performance by Page. Search, filters, sort, page and size live in the URL and are sent to the server; the CSV export uses the same filters.

const ALL = { value: '', label: 'All' };

export function PagesTab({ websiteId, auditId, params, update, version }: PerfTabProps) {
  const filters = perfPageFiltersFromUrl(params, auditId);
  const page = perfPageNumber(params);
  const size = perfPageSize(params);
  const key = `pages|${websiteId}|${params.toString()}|${version}`;
  const req = useRequest(key, (signal) => listPerformancePages(websiteId, { ...filters, pageNumber: page, pageSize: size }, signal), true);
  const [exporting, setExporting] = useState(false);
  const [exportError, setExportError] = useState<string | null>(null);

  const setFilter = (k: string, v: string) => update({ [k]: v || undefined, page: undefined });
  const hasFilters = ['q', 'device', 'source', 'type', 'status', 'metric'].some((k) => params.get(k));
  const clearAll = () => update({ q: undefined, device: undefined, source: undefined, type: undefined, status: undefined, metric: undefined, page: undefined });

  const sort = filters.sort;
  const dir = filters.direction ?? 'desc';
  const sortBy = (k: 'score' | 'measuredAt') => update({ sort: k, dir: sort === k && dir === 'desc' ? 'asc' : 'desc', page: undefined });
  const ariaSort = (k: 'score' | 'measuredAt') => (sort === k ? (dir === 'asc' ? 'ascending' : 'descending') : 'none');

  const exportCsv = async () => {
    setExporting(true);
    setExportError(null);
    try {
      const { blob, filename } = await exportPerformancePages(websiteId, filters);
      saveBlob(blob, filename);
      showToast('Export ready.');
    } catch (e) {
      setExportError(perfErrorMessage(e));
    } finally {
      setExporting(false);
    }
  };

  const d = req.data;
  const sources = (d?.sources ?? []).map((s) => ({ value: s, label: s }));

  return (
    <Card>
      <div className="so-pp__filters" role="search" aria-label="Page performance filters">
        <SearchBox value={params.get('q') ?? ''} placeholder="Search page URL or title…" label="Search by page URL or title" onSearch={(q) => setFilter('q', q)} />
        <FilterSelect label="Device" value={params.get('device') ?? ''} options={[ALL, ...PERF_DEVICES.map((v) => ({ value: v, label: v }))]} onChange={(v) => setFilter('device', v)} />
        <FilterSelect label="Source" value={params.get('source') ?? ''} options={[ALL, ...sources]} onChange={(v) => setFilter('source', v)} />
        <FilterSelect label="Measurement" value={params.get('type') ?? ''} options={[ALL, ...PERF_MEASUREMENTS.map((v) => ({ value: v, label: v }))]} onChange={(v) => setFilter('type', v)} />
        <FilterSelect label="Status" value={params.get('status') ?? ''} options={[ALL, ...PERF_RATINGS.map((v) => ({ value: v, label: RATING_LABEL[v] }))]} onChange={(v) => setFilter('status', v)} />
        <FilterSelect label="Metric" value={params.get('metric') ?? ''} options={[ALL, ...PERF_CWV.map((v) => ({ value: v, label: v }))]} onChange={(v) => setFilter('metric', v)} />
        <Button type="button" onClick={clearAll} disabled={!hasFilters}>Clear All</Button>
        <Button type="button" onClick={() => void exportCsv()} disabled={exporting || !d || d.totalCount === 0}><Download size={16} />{exporting ? 'Exporting…' : 'Export CSV'}</Button>
      </div>
      {exportError && <Alert variant="error">{exportError}</Alert>}
      {req.error && <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>}
      {req.loading && !d && <PerfSkeleton label="Loading pages" />}

      {d && d.items.length === 0 && (
        <PerfEmpty title={hasFilters ? 'No pages match these filters' : 'No pages available'}>
          {hasFilters ? 'Clear the filters to see every page.' : 'No performance data has been recorded for this audit yet.'}
        </PerfEmpty>
      )}

      {d && d.items.length > 0 && (
        <>
          <div className="so-table-scroll">
            <table className="so-table" aria-label="Performance by page">
              <thead>
                <tr>
                  <th scope="col">Page URL</th>
                  <th scope="col" aria-sort={ariaSort('score')}><button type="button" className="so-a11y-sortbtn" onClick={() => sortBy('score')}>Performance Score</button></th>
                  <th scope="col">LCP</th>
                  <th scope="col">INP</th>
                  <th scope="col">CLS</th>
                  <th scope="col">Source</th>
                  <th scope="col">Measurement Type</th>
                  <th scope="col">Device</th>
                  <th scope="col" aria-sort={ariaSort('measuredAt')}><button type="button" className="so-a11y-sortbtn" onClick={() => sortBy('measuredAt')}>Updated</button></th>
                  <th scope="col">Actions</th>
                </tr>
              </thead>
              <tbody>
                {d.items.map((r) => {
                  const to = performanceDetailPath(r.pageId, websiteId, auditId);
                  return (
                    <tr key={r.pageId}>
                      <td><Link to={to} title={r.url}>{pagePath(r.url)}</Link>{r.title && <div className="so-small so-text-muted">{r.title}</div>}</td>
                      <td><MetricCell metric={r.score} /></td>
                      <td><MetricCell metric={r.lcp} /></td>
                      <td><MetricCell metric={r.inp} /></td>
                      <td><MetricCell metric={r.cls} /></td>
                      <td>{r.source ?? '—'}</td>
                      <td><MeasurementBadge type={r.measurementType} /></td>
                      <td>{r.device ?? '—'}</td>
                      <td>{formatDateTime(r.measuredAt)}</td>
                      <td><Link to={to} className="btn so-btn" aria-label={`View details for ${pagePath(r.url)}`}>View Details</Link></td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
          <div className="so-pp__pager">
            <FactsPagination page={page} pageSize={size} totalCount={d.totalCount} noun="pages" onPage={(n) => update({ page: n === 1 ? undefined : String(n) })} />
            <FilterSelect label="Rows per page" value={String(size)} options={PERF_PAGE_SIZES.map((n) => ({ value: String(n), label: String(n) }))} onChange={(v) => update({ size: v === '10' ? undefined : v, page: undefined })} />
          </div>
        </>
      )}
    </Card>
  );
}
