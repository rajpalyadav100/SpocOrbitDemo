import { memo, useCallback, useEffect, useRef, useState, type KeyboardEvent, type MouseEvent, type RefObject } from 'react';
import { WorkflowStatusChip } from '../../verification/VerifiedFixedChip';
import { ChevronLeft, ChevronRight, ExternalLink, Eye } from '../../../components/icons';
import type { PagedResult, Problem } from '../../../types/problems';
import { shortenUrlMiddle } from '../../accessibility/lib/format';
import { ReviewTypeChip } from '../../accessibility/components';
import { PROBLEM_COPY } from '../copy';
import { changeLabel, formatDate, relativeTime, sourceLabel } from '../lib/labels';
import { PAGE_SIZES, maxPage, problemPath } from '../lib/problemSearch';
import { ActionMenu, type MenuItem } from './ActionMenu';
import { ChangeStatusChip, SeverityBadge } from './ProblemChips';

// DG-PROB-001 FE: a real <table> on wide screens, a card per problem below 768 px.

const COLUMNS: Array<{ key: string; label: string }> = [
  { key: 'severity', label: 'Severity' },
  { key: 'rule', label: 'Problem' },
  { key: 'category', label: 'Category' },
  { key: 'website', label: 'Website' },
  { key: 'url', label: 'Page' },
  { key: 'occurrences', label: 'Occurrences' },
  { key: 'firstSeen', label: 'First seen' },
];

// FE-ON-016: the Figma shows seven data columns. Occurrences and First seen stay on screen (under the problem name) and stay sortable
// through the URL (?sort=occurrences / firstSeen), but no longer have their own columns.
const SHOWN_COLUMNS = COLUMNS.filter((c) => c.key !== 'occurrences' && c.key !== 'firstSeen');

export const rowKey = (p: Problem): string => `${p.source}-${p.id}`;

export const sortDirection =(sort: string, key: string): 'ascending' | 'descending' | 'none' =>
  sort === key ? 'ascending' : sort === `-${key}` ? 'descending' : 'none';

function captionText(sort: string): string {
  const key = sort.replace(/^-/, '');
  const label = (COLUMNS.find((c) => c.key === key)?.label ?? key).toLowerCase();
  if (key === 'severity') return `Problems, sorted by severity, ${sort.startsWith('-') ? 'highest' : 'lowest'} first`;
  return `Problems, sorted by ${label}, ${sort.startsWith('-') ? 'descending' : 'ascending'}`;
}

interface RowProps {
  item: Problem;
  title: string;
  index: number;
  tabIndex: number;
  onOpen: (item: Problem, e: MouseEvent) => void;
  onFocusRow: (index: number) => void;
}

interface RowExtras {
  checked: boolean;
  onToggle: (item: Problem) => void;
  menuItems: (item: Problem) => MenuItem[];
}

const pagePath = (url: string): string => {
  try {
    const u = new URL(url);
    return `${u.pathname}${u.search}` || '/';
  } catch {
    return url;
  }
};

function ProblemLink({ item, title, index, tabIndex, onOpen, onFocusRow }: RowProps) {
  const name = [title, item.severity, item.changeStatus ? changeLabel(item.changeStatus) : null, item.websiteName, item.url ? pagePath(item.url) : null]
    .filter(Boolean).join(', ');
  return (
    <a
      className="so-finding__link"
      href={problemPath(item.source, item.id)}
      data-row-link
      tabIndex={tabIndex}
      aria-label={name}
      title={item.url || undefined}
      onFocus={() => onFocusRow(index)}
      onClick={(e) => onOpen(item, e)}
    >
      {title}
    </a>
  );
}

const FirstSeen = ({ iso }: { iso: string }) => (
  <time dateTime={iso} title={formatDate(iso)}>
    {relativeTime(iso)}<span className="visually-hidden"> ({formatDate(iso)})</span>
  </time>
);

const ProblemRow = memo(function ProblemRow(props: RowProps & RowExtras) {
  const { item, checked, onToggle, menuItems } = props;
  return (
    <tr className={checked ? 'so-prob-row--selected' : undefined}>
      <td className="so-prob-check">
        <input type="checkbox" checked={checked} onChange={() => onToggle(item)} aria-label={`Select ${props.title} on ${item.websiteName}`} />
      </td>
      <td><SeverityBadge severity={item.severity} /></td>
      <td className="so-prob-problem">
        <ProblemLink {...props} />
        <div className="so-prob-chips">
          <ChangeStatusChip status={item.changeStatus} />
          {item.reviewType === 'NeedsReview' && <ReviewTypeChip reviewType="NeedsReview" />}
          <span className="so-text-muted so-small so-prob-seen">{item.occurrences ?? 1}× · first seen <FirstSeen iso={item.firstSeenAt} /></span>
        </div>
      </td>
      <td className="so-text-muted">{sourceLabel(item.source)}</td>
      <td className="so-text-muted">{item.websiteName}</td>
      <td className="so-text-muted so-table__url" title={item.url || undefined}>
        {item.url ? (
          <a href={item.url} target="_blank" rel="noopener noreferrer" className="so-prob-url">
            <span className="so-prob-url__text">{shortenUrlMiddle(item.url, 48)}</span>
            <ExternalLink size={14} />
            <span className="visually-hidden"> (opens in a new tab)</span>
          </a>
        ) : PROBLEM_COPY.wholeSite}
      </td>
      <td className="so-text-muted"><span className={`so-prob-status so-prob-status--${String(item.status).toLowerCase()}`}><WorkflowStatusChip status={item.status} /></span></td>
      <td className="so-prob-actions">
        <a
          className="so-prob-view"
          href={problemPath(item.source, item.id)}
          aria-label={`View details, ${item.websiteName}${item.url ? ` ${pagePath(item.url)}` : ''}`}
          onClick={(e) => props.onOpen(item, e)}
        >
          <Eye size={16} />
        </a>
        <ActionMenu variant="kebab" label={`More actions, ${props.title}`} items={menuItems(item)} />
      </td>
    </tr>
  );
});

interface TableProps {
  items: Problem[];
  ruleTitles: Map<string, string>;
  sort: string;
  busy: boolean;
  narrow: boolean;
  captionRef: RefObject<HTMLTableCaptionElement>;
  selected: ReadonlySet<string>;
  onSort: (key: string) => void;
  onOpen: (item: Problem, e: MouseEvent) => void;
  onToggle: (item: Problem) => void;
  onTogglePage: (all: boolean) => void;
  menuItems: (item: Problem) => MenuItem[];
}

export function ProblemTable({ items, ruleTitles, sort, busy, narrow, captionRef, selected, onSort, onOpen, onToggle, onTogglePage, menuItems }: TableProps) {
  const [active, setActive] = useState(0);
  const allRef = useRef<HTMLInputElement>(null);
  const allChecked = items.length > 0 && items.every((p) => selected.has(rowKey(p)));
  const someChecked = !allChecked && items.some((p) => selected.has(rowKey(p)));
  useEffect(() => {
    if (allRef.current) allRef.current.indeterminate = someChecked;
  }, [someChecked]);
  const onFocusRow = useCallback((i: number) => setActive(i), []);
  const titleOf = (p: Problem) => ruleTitles.get(p.ruleCode) ?? p.ruleCode;

  if (narrow) {
    return (
      <>
        <p ref={captionRef as unknown as RefObject<HTMLParagraphElement>} tabIndex={-1} className="visually-hidden">{captionText(sort)}</p>
        <ul className="so-a11y-plainlist so-prob-cards-list" aria-busy={busy}>
          {items.map((p, i) => (
            <li key={rowKey(p)} className="so-prob-mcard">
              <label className="so-prob-mcard__select">
                <input type="checkbox" checked={selected.has(rowKey(p))} onChange={() => onToggle(p)} /> Select
                <span className="visually-hidden"> {titleOf(p)} on {p.websiteName}</span>
              </label>
              <div className="so-prob-chips"><SeverityBadge severity={p.severity} /><ChangeStatusChip status={p.changeStatus} /><ReviewTypeChip reviewType={p.reviewType ?? 'Automated'} /></div>
              <ProblemLink item={p} title={titleOf(p)} index={i} tabIndex={0} onOpen={onOpen} onFocusRow={onFocusRow} />
              <div className="so-text-muted so-small">{p.websiteName}</div>
              <div className="so-text-muted so-small" title={p.url || undefined}>{p.url ? shortenUrlMiddle(pagePath(p.url), 40) : PROBLEM_COPY.wholeSite}</div>
              <div className="so-text-muted so-small">First seen <FirstSeen iso={p.firstSeenAt} /></div>
            </li>
          ))}
        </ul>
      </>
    );
  }

  const onKeyDown = (e: KeyboardEvent<HTMLTableSectionElement>) => {
    if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return;
    const links = Array.from(e.currentTarget.querySelectorAll<HTMLAnchorElement>('a[data-row-link]'));
    const next = Math.max(0, Math.min(links.length - 1, active + (e.key === 'ArrowDown' ? 1 : -1)));
    e.preventDefault();
    links[next]?.focus();
  };

  return (
    <div className="so-table-scroll" aria-busy={busy}>
      <table className="so-table so-prob-table">
        <caption ref={captionRef} tabIndex={-1} className="so-prob-caption">{captionText(sort)}</caption>
        <thead>
          <tr>
            <th scope="col" className="so-prob-check">
              <input ref={allRef} type="checkbox" checked={allChecked} onChange={(e) => onTogglePage(e.target.checked)} aria-label="Select all problems on this page" />
            </th>
            {SHOWN_COLUMNS.map((c) => (
              <th scope="col" key={c.key} aria-sort={sortDirection(sort, c.key)} className={c.key === 'rule' ? 'so-prob-sticky' : undefined}>
                <button type="button" className="so-a11y-sortbtn" onClick={() => onSort(c.key)}>{c.label}</button>
              </th>
            ))}
            <th scope="col">Status</th>
            <th scope="col">Actions</th>
          </tr>
        </thead>
        <tbody onKeyDown={onKeyDown}>
          {items.map((p, i) => (
            <ProblemRow key={rowKey(p)} item={p} title={titleOf(p)} index={i} tabIndex={i === active ? 0 : -1} onOpen={onOpen} onFocusRow={onFocusRow}
              checked={selected.has(rowKey(p))} onToggle={onToggle} menuItems={menuItems} />
          ))}
        </tbody>
      </table>
    </div>
  );
}

interface PaginationProps {
  page: PagedResult<Problem>;
  capped: boolean;
  onPage: (n: number) => void;
  onPageSize: (n: number) => void;
}

export function ProblemPagination({ page, capped, onPage, onPageSize }: PaginationProps) {
  const last = maxPage(page.totalCount, page.pageSize);
  const from = (page.page - 1) * page.pageSize + 1;
  const to = Math.min(page.page * page.pageSize, page.totalCount);
  const start = Math.max(1, Math.min(page.page - 2, last - 4));
  const numbers = Array.from({ length: Math.min(5, last) }, (_, i) => start + i).filter((n) => n <= last);
  const pageButton = (n: number) => (
    <button key={n} type="button" className={`so-prob-pg${n === page.page ? ' so-prob-pg--on' : ''}`} aria-current={n === page.page ? 'page' : undefined}
      aria-label={`Page ${n}`} onClick={() => onPage(n)}>{n}</button>
  );
  const firstShown = numbers[0];
  const lastShown = numbers[numbers.length - 1];
  const total = `${page.totalCount.toLocaleString()}${capped ? '+' : ''}`;
  return (
    <nav className="so-pagination" aria-label="Problem list pagination">
      <div>
        <p className="so-text-muted so-small mb-0" role="status" aria-live="polite">
          Showing {from.toLocaleString()} – {to.toLocaleString()} of {total} problems
        </p>
        {capped && <p className="so-text-muted so-small mb-0">{PROBLEM_COPY.capped}</p>}
      </div>
      <div className="so-pagination__buttons">
        <label className="so-small so-prob-pagesize">
          Rows per page:{' '}
          <select value={page.pageSize} onChange={(e) => onPageSize(Number(e.target.value))}>
            {PAGE_SIZES.map((s) => <option key={s} value={s}>{s}</option>)}
          </select>
        </label>
        <div className="so-prob-pager">
          <button type="button" className="so-prob-pg" disabled={page.page <= 1} onClick={() => onPage(page.page - 1)} aria-label="Previous page"><ChevronLeft size={16} /></button>
          {firstShown > 1 && pageButton(1)}
          {firstShown > 2 && <span className="so-pagination__gap" aria-hidden="true">…</span>}
          {numbers.map(pageButton)}
          {lastShown < last - 1 && <span className="so-pagination__gap" aria-hidden="true">…</span>}
          {lastShown < last && pageButton(last)}
          <button type="button" className="so-prob-pg" disabled={page.page >= last} onClick={() => onPage(page.page + 1)} aria-label="Next page"><ChevronRight size={16} /></button>
        </div>
      </div>
    </nav>
  );
}
