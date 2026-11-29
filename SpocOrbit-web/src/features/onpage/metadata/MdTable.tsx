import { useCallback, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Copy } from '../../../components/icons';
import { showToast } from '../../../components/Toast';
import type { PagedResult } from '../../../types';
import type { MdListParams } from '../../../types/metadataAnalysis';
import { copyText } from '../../fixes/lib/code';
import { formatNumber } from '../lib';
import { FilterSelect, SearchBox } from '../pageFacts/Controls';
import { useRequest } from '../pageFacts/hooks';
import { nextSort, sortDirection } from '../pageFacts/lib';
import { PAGE_SIZES, pageNumberOf, pageSizeOf, pageWindow, slug } from './lib';

/** The request shape a table loads with. Metadata Analysis is the default; DG-ON-006 passes its own params type. */
interface BaseParams {
  pageNumber: number;
  pageSize: number;
}

// DG-ON-005: one generic server-side table (search, filters, sort, page size, page numbers - all in the URL).
// Only the mounted table loads data, so an inactive tab costs nothing.

export interface Column<T> {
  header: string;
  /** URL sort key; the column is sortable only when the backend supports it. */
  sortKey?: string;
  cell: (row: T, rowNumber: number) => ReactNode;
}

export interface FilterDef {
  param: string;
  label: string;
  options: ReadonlyArray<{ value: string; label: string }>;
}

interface Props<T, P extends BaseParams> {
  /** Table `aria-label` and request-key prefix. */
  name: string;
  noun: string;
  /** Website + audit (+ anything else that scopes the data); a change reloads and drops the previous rows. */
  scope: string;
  params: URLSearchParams;
  update: (patch: Record<string, string | undefined>) => void;
  searchLabel: string;
  searchPlaceholder: string;
  emptyTitle: string;
  emptyText: string;
  filters: FilterDef[];
  /** Filter values parsed from the URL (validated by the caller); the same object feeds the CSV export. */
  listFilters: Omit<P, 'pageNumber' | 'pageSize'>;
  columns: Column<T>[];
  rowKey: (row: T) => string;
  load: (p: P, signal?: AbortSignal) => Promise<PagedResult<T>>;
  /** Extra controls at the right end of the filter row (e.g. Export CSV). */
  trailing?: ReactNode;
  /** Hides the search box for a list whose API has no search. */
  noSearch?: boolean;
}

const allOr = (options: FilterDef['options']) => [{ value: '', label: 'All' }, ...options];

function SortHeader({ label, field, sort, onSort }: { label: string; field: string; sort: string | undefined; onSort: (f: string) => void }) {
  return (
    <th scope="col" aria-sort={sortDirection(sort, field)}>
      <button type="button" className="so-a11y-sortbtn" onClick={() => onSort(field)}>{label}</button>
    </th>
  );
}

export function MdTable<T, P extends BaseParams = MdListParams>({
  name, noun, scope, params, update, searchLabel, searchPlaceholder, emptyTitle, emptyText, filters, listFilters, columns, rowKey, load, trailing, noSearch,
}: Props<T, P>) {
  const page = pageNumberOf(params);
  const size = pageSizeOf(params);
  const q = params.get('q') ?? '';
  const sort = params.get('sort') ?? undefined;
  const filtered = !!(q || filters.some((f) => params.get(f.param)));

  const list = useRequest(
    `${name}|${scope}|${page}|${size}|${JSON.stringify(listFilters)}`,
    (signal) => load({ pageNumber: page, pageSize: size, ...listFilters } as P, signal),
    true,
  );
  const onSearch = useCallback((v: string) => update({ q: v || undefined, page: undefined }), [update]);
  const data = list.data;
  const last = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1;

  return (
    <div>
      <div className="so-pf__controls">
        {!noSearch && <SearchBox value={q} label={searchLabel} placeholder={searchPlaceholder} onSearch={onSearch} />}
        {filters.map((f) => (
          <FilterSelect
            key={f.param}
            label={f.label}
            value={f.options.some((o) => o.value === params.get(f.param)) ? params.get(f.param)! : ''}
            options={allOr(f.options)}
            onChange={(v) => update({ [f.param]: v || undefined, page: undefined })}
          />
        ))}
        {trailing}
      </div>

      {list.error && <Alert variant="error">{list.error} <Button type="button" onClick={() => list.reload()}>Retry</Button></Alert>}
      {list.loading && !data && <div className="so-skeleton so-pf__skeleton" role="status" aria-label={`Loading ${noun}`} />}

      {data && data.items.length === 0 && (
        <div className="so-empty">
          <div className="so-empty__title">{filtered ? 'No records match your filters' : emptyTitle}</div>
          <div className="so-text-muted">{filtered ? 'Change the search or filters to see more records.' : emptyText}</div>
        </div>
      )}

      {data && data.items.length > 0 && (
        <>
          <div className="so-table-scroll" aria-busy={list.loading}>
            <table className="so-table so-pf__table so-md__table" aria-label={name}>
              <thead>
                <tr>
                  <th scope="col">#</th>
                  {columns.map((c) => c.sortKey
                    ? <SortHeader key={c.header} label={c.header} field={c.sortKey} sort={sort} onSort={(f) => update({ sort: nextSort(sort, f), page: undefined })} />
                    : <th key={c.header} scope="col">{c.header}</th>)}
                </tr>
              </thead>
              <tbody>
                {data.items.map((r, i) => (
                  <tr key={rowKey(r)}>
                    <td>{(page - 1) * data.pageSize + i + 1}</td>
                    {columns.map((c) => <td key={c.header}>{c.cell(r, i)}</td>)}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <nav className="so-md__pager" aria-label={`${name} pagination`}>
            <p className="mb-0" role="status" aria-live="polite">
              Showing {((page - 1) * data.pageSize + 1).toLocaleString()}–{Math.min(page * data.pageSize, data.totalCount).toLocaleString()} of {formatNumber(data.totalCount)} {noun}
            </p>
            <label className="so-md__size">
              <span>Rows per page:</span>
              <select value={size} onChange={(e) => update({ size: Number(e.target.value) === PAGE_SIZES[0] ? undefined : e.target.value, page: undefined })}>
                {PAGE_SIZES.map((s) => <option key={s} value={s}>{s}</option>)}
              </select>
            </label>
            <div className="so-md__pages">
              <button type="button" className="so-pf__pager-btn" disabled={page <= 1} onClick={() => update({ page: page - 1 > 1 ? String(page - 1) : undefined })} aria-label="Previous page"><span aria-hidden="true">‹</span></button>
              {pageWindow(page, last).map((n, i) => n === '…'
                ? <span key={`gap-${i}`} aria-hidden="true">…</span>
                : (
                  <button key={n} type="button" className={`so-pf__pager-btn${n === page ? ' so-md__page--current' : ''}`} aria-current={n === page ? 'page' : undefined}
                    aria-label={`Page ${n}`} onClick={() => update({ page: n > 1 ? String(n) : undefined })}>{n}</button>
                ))}
              <button type="button" className="so-pf__pager-btn" disabled={page >= last} onClick={() => update({ page: String(page + 1) })} aria-label="Next page"><span aria-hidden="true">›</span></button>
            </div>
          </nav>
        </>
      )}
    </div>
  );
}

// ---- Shared cells ----

/** Text plus colour, so state is never colour alone. */
export const Chip = ({ value, label }: { value: string | null | undefined; label?: string }) =>
  value ? <span className={`so-md-chip so-md-chip--${slug(value)}`}>{label ?? value}</span> : <span className="so-text-muted" aria-label="Not available">—</span>;

/** Long text is cut; the full value is the tooltip and reachable by keyboard focus. */
export function Clip({ text, max = 240 }: { text: string | null | undefined; max?: number }) {
  if (!text) return <span className="so-text-muted" aria-label="Not available">—</span>;
  return <span className="so-pf__trunc" style={{ maxWidth: max }} title={text} tabIndex={0}>{text}</span>;
}

/** Path link plus a button that copies the complete URL. */
export function UrlCell({ to, url, path }: { to?: string; url: string; path: string }) {
  const copy = async () => showToast((await copyText(url)) === 'copied' ? 'URL copied' : 'Copy is not available in this browser');
  return (
    <span className="so-md__url">
      {to ? <Link to={to} title={url}>{path}</Link> : <span title={url}>{path}</span>}
      <button type="button" className="so-pf__icon-link" aria-label={`Copy URL ${url}`} onClick={() => void copy()}><Copy size={14} /></button>
    </span>
  );
}
