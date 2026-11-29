import { useCallback } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Eye } from '../../../components/icons';
import { listPageFacts } from '../../../api/pageFactsApi';
import { formatNumber, pagePath } from '../lib';
import { FactsPagination, FilterSelect, RowActions, SearchBox, StatusChip, Trunc, pageNumber, type TabProps } from './Controls';
import { useRequest } from './hooks';
import { EXTRACTION_STATUSES, PAGE_SIZE, pageDetailPath, sortDirection, toApiSort } from './lib';

const STATUS_OPTIONS = [{ value: '', label: 'All' }, ...EXTRACTION_STATUSES.map((s) => ({ value: s, label: s }))];
const TYPE_OPTIONS = [{ value: '', label: 'All' }, { value: 'HTML', label: 'HTML' }, { value: 'NonHtml', label: 'Non-HTML' }];
const ISSUE_OPTIONS = [{ value: '', label: 'All' }, { value: 'HasIssues', label: 'Has Issues' }, { value: 'NoIssues', label: 'No Issues' }];

/** Next sort for a column: ascending, then descending, then ascending again. */
const nextSort = (sort: string | undefined, key: string): string => (sort === key ? `-${key}` : key);

/** Pages tab: server-side search, filters, sorting and pagination. All state lives in the URL. */
export function PagesTab({ websiteId, auditId, params, update }: TabProps) {
  const page = pageNumber(params);
  const q = params.get('q') ?? '';
  const statusParam = params.get('status');
  const status = EXTRACTION_STATUSES.find((s) => s === statusParam);
  const type = (['HTML', 'NonHtml'] as const).find((t) => t === params.get('type'));
  const issues = (['HasIssues', 'NoIssues'] as const).find((i) => i === params.get('issues'));
  const sort = params.get('sort') ?? undefined;
  const filtered = !!(q || status || type || issues);

  const list = useRequest(
    `pages|${websiteId}|${auditId}|${page}|${q}|${status ?? ''}|${type ?? ''}|${issues ?? ''}|${sort ?? ''}`,
    () => listPageFacts(websiteId, auditId, { pageNumber: page, pageSize: PAGE_SIZE, search: q, status, type, issues, ...toApiSort(sort) }),
    true,
  );

  const onSearch = useCallback((v: string) => update({ q: v || undefined, page: undefined }), [update]);
  const onSort = (key: string) => update({ sort: nextSort(sort, key), page: undefined });
  const data = list.data;

  return (
    <div>
      <div className="so-pf__controls">
        <SearchBox value={q} label="Search pages" placeholder="Search page URL, title or keyword..." onSearch={onSearch} />
        <FilterSelect label="Status" value={status ?? ''} options={STATUS_OPTIONS} onChange={(v) => update({ status: v || undefined, page: undefined })} />
        <FilterSelect label="Type" value={type ?? ''} options={TYPE_OPTIONS} onChange={(v) => update({ type: v || undefined, page: undefined })} />
        <FilterSelect label="Issues" value={issues ?? ''} options={ISSUE_OPTIONS} onChange={(v) => update({ issues: v || undefined, page: undefined })} />
        {data && data.totalCount > 0 && (
          <FactsPagination page={data.page} pageSize={data.pageSize} totalCount={data.totalCount} noun="pages" onPage={(n) => update({ page: n > 1 ? String(n) : undefined })} />
        )}
      </div>

      {list.error && (
        <Alert variant="error">
          {list.error} <Button type="button" onClick={() => list.reload()}>Retry</Button>
        </Alert>
      )}
      {list.loading && !data && <div className="so-skeleton so-pf__skeleton" role="status" aria-label="Loading pages" />}

      {data && data.items.length === 0 && (
        <div className="so-empty">
          <div className="so-empty__title">{filtered ? 'No pages match your search' : 'No pages to show'}</div>
          <div className="so-text-muted">{filtered ? 'Change the search or filters to see more pages.' : 'This audit has no extracted pages.'}</div>
        </div>
      )}

      {data && data.items.length > 0 && (
        <>
          <div className="so-table-scroll" aria-busy={list.loading}>
            <table className="so-table so-pf__table" aria-label="Extracted pages">
              <thead>
                <tr>
                  <th scope="col">#</th>
                  <SortHeader label="Page URL" field="url" sort={sort} onSort={onSort} />
                  <SortHeader label="Title" field="title" sort={sort} onSort={onSort} />
                  <th scope="col">Meta Description</th>
                  <SortHeader label="H1 Count" field="h1Count" sort={sort} onSort={onSort} />
                  <SortHeader label="Word Count" field="wordCount" sort={sort} onSort={onSort} />
                  <SortHeader label="Images" field="imageCount" sort={sort} onSort={onSort} />
                  <th scope="col">Links (Int/Ext)</th>
                  <th scope="col">Status</th>
                  <th scope="col">Actions</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((r, i) => {
                  const to = pageDetailPath(r.crawlPageId, websiteId, auditId);
                  return (
                    <tr key={r.crawlPageId}>
                      <td>{(page - 1) * PAGE_SIZE + i + 1}</td>
                      <td><Link to={to} title={r.url}>{pagePath(r.url)}</Link></td>
                      <td><Trunc text={r.title} /></td>
                      <td><Trunc text={r.metaDescription} /></td>
                      <td>{formatNumber(r.h1Count)}</td>
                      <td>{formatNumber(r.wordCount)}</td>
                      <td>{formatNumber(r.imageCount)}</td>
                      <td>{formatNumber(r.internalLinks)} / {formatNumber(r.externalLinks)}</td>
                      <td><StatusChip status={r.extractionStatus} /></td>
                      <td className="so-pf__actions">
                        <Link to={to} className="so-pf__icon-link" aria-label={`View details for ${pagePath(r.url)}`}><Eye size={16} /></Link>
                        <RowActions detailTo={to} pageUrl={r.url} label={pagePath(r.url)} />
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </>
      )}
    </div>
  );
}

function SortHeader({ label, field, sort, onSort }: { label: string; field: string; sort: string | undefined; onSort: (field: string) => void }) {
  return (
    <th scope="col" aria-sort={sortDirection(sort, field)}>
      <button type="button" className="so-a11y-sortbtn" onClick={() => onSort(field)}>{label}</button>
    </th>
  );
}
