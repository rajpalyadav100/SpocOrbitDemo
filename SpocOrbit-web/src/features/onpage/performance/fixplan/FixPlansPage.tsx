import { Link } from 'react-router-dom';
import { Alert } from '../../../../components/Alert';
import { Button } from '../../../../components/Button';
import { Card } from '../../../../components/Card';
import { listFixPlans } from '../../../../api/performanceFixApi';
import type { FixPlanStatus } from '../../../../types/performanceFix';
import { ONPAGE_PATH, formatDateTime, pagePath, withWebsite } from '../../lib';
import { FactsPagination, FilterSelect, SearchBox } from '../../pageFacts/Controls';
import { useRequest } from '../../pageFacts/hooks';
import { PerfEmpty, PerfSkeleton } from '../PerfBits';
import { perfPageNumber, performancePath } from '../lib';
import { FixPlanShell, type FixPlanContext } from './FixPlanShell';
import { FIX_PAGE_SIZE, fixPlanPath } from './lib';

// FE-ON-012-F2: Fix Plans list for the website (or one page via `?pageId=`). Filters and paging live in the URL.

const PLAN_STATUSES: ReadonlyArray<FixPlanStatus> = ['Draft', 'Active', 'Completed', 'Archived'];

export function FixPlansPage() {
  return (
    <FixPlanShell
      title="Fix Plans"
      description="Page-wise implementation plans to improve performance and Core Web Vitals."
      crumbs={(websiteId, auditId) => [
        { label: 'Monitoring' },
        { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
        { label: 'Page Performance', to: websiteId ? performancePath(websiteId, auditId) : undefined },
        { label: 'Fix Plans' },
      ]}
    >
      {(ctx) => <Body {...ctx} />}
    </FixPlanShell>
  );
}

function Body({ websiteId, auditId, params, update }: FixPlanContext) {
  const q = params.get('q') ?? '';
  const status = PLAN_STATUSES.find((s) => s === params.get('status'));
  const pageId = params.get('pageId') ?? undefined;
  const page = perfPageNumber(params);
  const req = useRequest(`fplans|${websiteId}|${params.toString()}`, (signal) =>
    listFixPlans(websiteId, { search: q || undefined, status, pageId, pageNumber: page, pageSize: FIX_PAGE_SIZE }, signal), true);
  const d = req.data;

  return (
    <>
      <div className="so-onpage__toolbar">
        <Link to={performancePath(websiteId, auditId, 'pages')} className="btn so-btn so-onpage__btn">Choose a page to plan</Link>
      </div>
      <Card>
        <div className="so-pp__filters">
          <SearchBox value={q} label="Search fix plans" placeholder="Search plan name or page URL" onSearch={(v) => update({ q: v || undefined, page: undefined }, true)} />
          <FilterSelect label="Status" value={status ?? ''} options={[{ value: '', label: 'All' }, ...PLAN_STATUSES.map((s) => ({ value: s, label: s }))]}
            onChange={(v) => update({ status: v || undefined, page: undefined })} />
          {pageId && <Button type="button" onClick={() => update({ pageId: undefined, page: undefined })}>Show plans for all pages</Button>}
        </div>

        {req.error && <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>}
        {req.loading && !d && <PerfSkeleton label="Loading fix plans" />}
        {d && d.items.length === 0 && (
          <PerfEmpty title="No fix plans">{q || status || pageId ? 'No fix plans match these filters.' : 'Open a page, select its recommendations and create a fix plan to start tracking improvements.'}</PerfEmpty>
        )}
        {d && d.items.length > 0 && (
          <>
            <div className="so-table-scroll">
              <table className="so-table so-a11y-table" aria-label="Fix plans">
                <thead>
                  <tr><th scope="col">Plan</th><th scope="col">Page</th><th scope="col">Status</th><th scope="col">Baseline → Target</th><th scope="col">Progress</th><th scope="col">Created by</th><th scope="col">Updated</th></tr>
                </thead>
                <tbody>
                  {d.items.map((p) => (
                    <tr key={p.id}>
                      <td data-label="Plan"><Link to={fixPlanPath(p.id, websiteId, auditId)}>{p.name}</Link></td>
                      <td data-label="Page" title={p.pageUrl}>{pagePath(p.pageUrl)}</td>
                      <td data-label="Status">{p.status}</td>
                      <td data-label="Baseline → Target" className="so-pp__num">{p.baselineScore ?? 'Unavailable'} → {p.targetScore ?? 'No target'}</td>
                      <td data-label="Progress" className="so-pp__num">{p.completedItems} of {p.totalItems} ({Math.round(p.completionPercent)}%)</td>
                      <td data-label="Created by">{p.createdBy}</td>
                      <td data-label="Updated">{formatDateTime(p.updatedAt)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <FactsPagination page={page} pageSize={d.pageSize} totalCount={d.totalCount} noun="fix plans" onPage={(n) => update({ page: n === 1 ? undefined : String(n) })} />
          </>
        )}
      </Card>
    </>
  );
}
