import { useEffect, useRef } from 'react';
import { Eye, ExternalLink } from '../../components/icons';
import type { Problem } from '../../types/problems';
import { formatDateTime, humanizeRuleCode } from '../onpage/lib';
import { safeHttpUrl, sortDirection } from '../onpage/pageFacts/lib';
import { categoryLabel } from './seoIssuesLib';
import { SeoFindingSeverityBadge, SeoFindingStatusBadge } from './SeoFindingBadges';

interface Props {
  items: Problem[];
  sort: string;
  onSort: (key: string) => void;
  selected: ReadonlySet<string>;
  onToggle: (id: string) => void;
  onTogglePage: (selectAll: boolean) => void;
  onView: (finding: Problem) => void;
}

function SortTh({ label, field, sort, onSort }: { label: string; field: string; sort: string; onSort: (f: string) => void }) {
  return (
    <th scope="col" aria-sort={sortDirection(sort, field)}>
      <button type="button" className="so-a11y-sortbtn" onClick={() => onSort(field)}>{label}</button>
    </th>
  );
}

/** FE-ON-016: findings table. Long URLs are cut with an ellipsis; the full URL is the tooltip and the link target. */
export function SeoFindingsTable({ items, sort, onSort, selected, onToggle, onTogglePage, onView }: Props) {
  const allRef = useRef<HTMLInputElement>(null);
  const pageSelected = items.filter((i) => selected.has(i.id)).length;
  const all = items.length > 0 && pageSelected === items.length;

  useEffect(() => {
    if (allRef.current) allRef.current.indeterminate = pageSelected > 0 && !all;
  }, [pageSelected, all]);

  return (
    <div className="so-table-scroll">
      <table className="so-table so-pf__table so-md__table so-fnd__table" aria-label="SEO findings">
        <thead>
          <tr>
            <th scope="col" className="so-fnd__check">
              <input ref={allRef} type="checkbox" checked={all} onChange={(e) => onTogglePage(e.target.checked)} aria-label="Select all findings on this page" />
            </th>
            <SortTh label="Severity" field="severity" sort={sort} onSort={onSort} />
            <SortTh label="Issue Code" field="rule" sort={sort} onSort={onSort} />
            <th scope="col">Issue Title</th>
            <SortTh label="Category" field="category" sort={sort} onSort={onSort} />
            <SortTh label="Page URL" field="url" sort={sort} onSort={onSort} />
            <th scope="col">Status</th>
            <SortTh label="Detected On" field="firstSeen" sort={sort} onSort={onSort} />
            <th scope="col">Actions</th>
          </tr>
        </thead>
        <tbody>
          {items.map((f) => {
            const href = safeHttpUrl(f.url);
            return (
              <tr key={f.id}>
                <td className="so-fnd__check">
                  <input type="checkbox" checked={selected.has(f.id)} onChange={() => onToggle(f.id)} aria-label={`Select ${f.ruleCode} on ${f.url}`} />
                </td>
                <td><SeoFindingSeverityBadge severity={f.severity} /></td>
                <td><strong>{f.ruleCode}</strong></td>
                <td>{humanizeRuleCode(f.ruleCode)}</td>
                <td>{categoryLabel(f.category)}</td>
                <td>
                  <span className="so-fnd__url">
                    <span className="so-fnd__url-text" title={f.url}>{f.url}</span>
                    {href && (
                      <a href={href} target="_blank" rel="noopener noreferrer" className="so-pf__icon-link" aria-label={`Open ${f.url} in a new tab`}>
                        <ExternalLink size={14} aria-hidden="true" />
                      </a>
                    )}
                  </span>
                </td>
                <td><SeoFindingStatusBadge status={f.problemStatus} /></td>
                <td>{formatDateTime(f.firstSeenAt)}</td>
                <td>
                  <button type="button" className="so-pf__icon-link" aria-label={`View details for ${f.ruleCode} on ${f.url}`} onClick={() => onView(f)}>
                    <Eye size={16} aria-hidden="true" />
                  </button>
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}
