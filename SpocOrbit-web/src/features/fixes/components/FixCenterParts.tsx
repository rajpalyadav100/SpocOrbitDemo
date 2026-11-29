import type { ReactNode } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { Button } from '../../../components/Button';
import { ChevronLeft, ChevronRight, Eye, FileText, Funnel, Info, Layers, Pencil, Pin, Search, Settings, User, Users } from '../../../components/icons';
import type {
  ConfidenceBand, FixCenterSummary, FixGroupListItem, FixType, ReviewMarkListItem,
} from '../../../types/fixes';
import type { ProblemFilterOptions } from '../../../types/problems';
import { SeverityBadge } from '../../problems/components/ProblemChips';
import { formatDate } from '../../problems/lib/labels';
import { FIX_COPY } from '../copy';
import { fixGroupPath, problemFixPath } from '../lib/routes';
import { fixTypeLabel } from '../lib/presentation';
import { ConfidenceChip, ReviewChip } from './FixPanels';

// FE-FIX-001: pieces of the Fix Center page. Everything shown here is server data rendered as text.

export interface FixFilterValues {
  websiteId: string; category: string; confidence: string; fixType: string; review: string; q: string; sort: string;
}

const BANDS: ConfidenceBand[] = ['High', 'Medium', 'Low'];
const TYPES: FixType[] = ['CodeChange', 'ContentChange', 'ConfigChange', 'GuidanceOnly'];
// Two glyphs from the approved design that the shared icon set lacks; same stroke style as icons.tsx.
function BarsIcon({ size = 18 }: { size?: number }) {
  return (
    <svg width={size} height={size} viewBox="0 0 24 24" fill="currentColor" aria-hidden="true">
      <rect x="4" y="11" width="4" height="9" rx="1" /><rect x="10" y="4" width="4" height="16" rx="1" /><rect x="16" y="8" width="4" height="12" rx="1" />
    </svg>
  );
}
function CodeIcon({ size = 18 }: { size?: number }) {
  return (
    <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <polyline points="8 7 3 12 8 17" /><polyline points="16 7 21 12 16 17" /><line x1="14" y1="5" x2="10" y2="19" />
    </svg>
  );
}

const TYPE_ICONS: Record<FixType, ReactNode> = {
  CodeChange: <CodeIcon size={16} />, ContentChange: <FileText size={16} />, ConfigChange: <Settings size={16} />, GuidanceOnly: <Info size={16} />,
};

/** `row` = label on the left, count on the right (list cards); `hero` = big count, label read by screen readers. */
function StatButton({ label, value, onClick, variant = 'row', icon, dot }: {
  label: string; value: number; onClick: () => void; variant?: 'row' | 'hero'; icon?: ReactNode; dot?: 'high' | 'medium' | 'low';
}) {
  return (
    <button type="button" className={`so-fix-stat so-fix-stat--${variant}`} onClick={onClick}>
      {variant === 'row' && (
        <span className="so-fix-stat__lead">
          {dot && <span className={`so-fix-dot so-fix-dot--${dot}`} aria-hidden="true" />}
          {icon && <span className="so-fix-stat__icon" aria-hidden="true">{icon}</span>}
          <span className="so-fix-stat__label">{label}</span>
        </span>
      )}
      <span className="so-fix-stat__value">{value}</span>
      {variant === 'hero' && <span className="visually-hidden">{label}</span>}
    </button>
  );
}

function SummaryCard({ icon, title, children, modifier }: { icon: ReactNode; title: string; children: ReactNode; modifier?: string }) {
  return (
    <section className={`so-fix-card${modifier ? ` so-fix-card--${modifier}` : ''}`}>
      <h3 className="so-fix-card__title"><span className="so-fix-card__icon" aria-hidden="true">{icon}</span>{title}</h3>
      {children}
    </section>
  );
}

/** Each count applies the matching filter (or opens the review tab). */
export function FixSummaryCards({ summary, onFilter, onReviewTab }: {
  summary: FixCenterSummary;
  onFilter: (patch: Partial<FixFilterValues>) => void;
  onReviewTab: (assignee: 'me' | 'all') => void;
}) {
  return (
    <div className="so-fix-summary">
      <SummaryCard icon={<Layers size={18} />} title="Problems with Suggested Fixes" modifier="hero">
        <StatButton variant="hero" label="Problems with suggested fixes" value={summary.problemsWithFixes} onClick={() => onFilter({})} />
        <p className="so-small so-text-muted mb-0">across {summary.fixGroups} fix group{summary.fixGroups === 1 ? '' : 's'}</p>
      </SummaryCard>
      <SummaryCard icon={<BarsIcon />} title="Typical Confidence">
        {BANDS.map((b) => (
          <StatButton key={b} dot={b.toLowerCase() as 'high' | 'medium' | 'low'} label={b} value={summary.byConfidenceBand[b] ?? 0} onClick={() => onFilter({ confidence: b })} />
        ))}
        <p className="so-small so-text-muted mb-0">{FIX_COPY.typicalHelp}</p>
      </SummaryCard>
      <SummaryCard icon={<Users size={18} />} title="Review &amp; Assignment">
        <StatButton icon={<Pencil size={16} />} label="Manual review required" value={summary.manualReviewRequired} onClick={() => onFilter({ review: 'Required' })} />
        <StatButton icon={<Pin size={16} />} label="Marked for review" value={summary.markedForReview} onClick={() => onReviewTab('all')} />
        <StatButton icon={<User size={16} />} label="Assigned to me" value={summary.assignedToMe} onClick={() => onReviewTab('me')} />
      </SummaryCard>
      <SummaryCard icon={<CodeIcon />} title="By Type">
        {TYPES.map((t) => (
          <StatButton key={t} icon={TYPE_ICONS[t]} label={fixTypeLabel(t)} value={summary.byFixType[t] ?? 0} onClick={() => onFilter({ fixType: t })} />
        ))}
      </SummaryCard>
    </div>
  );
}

const SORTS: Array<[string, string]> = [
  ['problemCount', 'Most problems'], ['severity', 'Severity'], ['confidence', 'Confidence'], ['rule', 'Rule'], ['elements', 'Elements'],
];

function Select({ id, label, value, onChange, children }: {
  id: string; label: string; value: string; onChange: (v: string) => void; children: ReactNode;
}) {
  return (
    <div className="so-fixc-field">
      <label htmlFor={id} className="so-fixc-field__label">{label}</label>
      <select id={id} className="form-select" value={value} onChange={(e) => onChange(e.target.value)}>{children}</select>
    </div>
  );
}

export function FixGroupFilters({ values, options, qInput, onQ, onChange, onClear }: {
  values: FixFilterValues; options: ProblemFilterOptions | null; qInput: string; onQ: (v: string) => void;
  onChange: (patch: Partial<FixFilterValues>) => void; onClear: () => void;
}) {
  const tooShort = qInput.trim().length === 1;
  return (
    <div className="so-fixc-filters" role="search" aria-label="Filter fixes">
      <div className="so-fixc-filters__head">
        <h3 className="so-fixc-filters__title"><Funnel size={18} aria-hidden="true" /> Filters</h3>
        <Button type="button" className="so-fixc-linkbtn" onClick={onClear}>Clear All</Button>
      </div>
      <div className="so-fixc-field">
        <label htmlFor="fix-q" className="so-fixc-field__label">Search rules</label>
        <div className="so-fixc-search">
          <Search size={16} className="so-fixc-search__icon" aria-hidden="true" />
          <input
            id="fix-q" type="search" className="form-control" placeholder="Search rules…" value={qInput}
            aria-describedby="fix-q-hint" aria-invalid={tooShort || undefined} onChange={(e) => onQ(e.target.value)}
          />
        </div>
        <span id="fix-q-hint" className={`so-small ${tooShort ? 'so-fixc-hint--warn' : 'so-text-muted'}`}>Type at least 2 characters</span>
      </div>
      <Select id="fix-website" label="Website" value={values.websiteId} onChange={(v) => onChange({ websiteId: v })}>
        <option value="">All websites</option>
        {(options?.websites ?? []).map((w) => <option key={w.websiteId} value={w.websiteId}>{w.name}</option>)}
      </Select>
      {/* Same single value as before: no chip pressed = all categories; pressing the active chip again clears it. */}
      <fieldset className="so-fixc-field so-fixc-cats">
        <legend className="so-fixc-field__label">Category</legend>
        <div className="so-fixc-chips">
          {(options?.categories ?? []).map((c) => (
            <button
              key={c.value} type="button" className={`so-fixc-chip${values.category === c.value ? ' so-fixc-chip--on' : ''}`}
              aria-pressed={values.category === c.value} onClick={() => onChange({ category: values.category === c.value ? '' : c.value })}
            >
              {c.label}
            </button>
          ))}
        </div>
      </fieldset>
      <Select id="fix-confidence" label="Typical confidence" value={values.confidence} onChange={(v) => onChange({ confidence: v })}>
        <option value="">Any</option>
        {BANDS.map((b) => <option key={b} value={b}>{b}</option>)}
      </Select>
      <Select id="fix-type" label="Fix type" value={values.fixType} onChange={(v) => onChange({ fixType: v })}>
        <option value="">Any</option>
        {TYPES.map((t) => <option key={t} value={t}>{fixTypeLabel(t)}</option>)}
      </Select>
      <Select id="fix-review" label="Review" value={values.review} onChange={(v) => onChange({ review: v })}>
        <option value="">Any</option>
        <option value="None">None</option>
        <option value="Recommended">Recommended</option>
        <option value="Required">Required</option>
      </Select>
      <Select id="fix-sort" label="Sort by" value={values.sort || 'problemCount'} onChange={(v) => onChange({ sort: v })}>
        {SORTS.map(([v, l]) => <option key={v} value={v}>{l}</option>)}
      </Select>
    </div>
  );
}

export function FixGroupList({ groups, websiteId }: { groups: FixGroupListItem[]; websiteId: string }) {
  const location = useLocation();
  const from = `${location.pathname}${location.search}`;
  return (
    <div className="so-table-scroll">
      <table className="so-table so-fixc-table" aria-label="Fix groups">
        <thead>
          <tr>
            <th scope="col">Fix Group</th><th scope="col">Category</th><th scope="col">Fix Type</th><th scope="col">Confidence</th>
            <th scope="col">Review</th><th scope="col">Problems</th><th scope="col"><span className="visually-hidden">Actions</span><span aria-hidden="true">Actions</span></th>
          </tr>
        </thead>
        <tbody>
          {groups.map((g) => {
            const to = fixGroupPath(g.ruleCode, { websiteId });
            return (
              <tr key={g.ruleCode}>
                <td className="so-fixc-table__group">
                  <Link to={to} state={{ from }} className="so-finding__link so-fix-group__title">{g.ruleTitle}</Link>
                  <p className="so-small so-text-muted mb-0 so-fix-group__impact" title={g.impactSummary}>{g.impactSummary}</p>
                </td>
                <td><span className="so-fixc-pill so-fixc-pill--cat">{g.category}</span></td>
                <td><span className="so-fixc-pill">{fixTypeLabel(g.fixType)}</span></td>
                <td><ConfidenceChip band={g.baseConfidenceBand} /></td>
                <td>
                  <div className="so-fix-group__chiprow">
                    <ReviewChip requirement={g.defaultReviewRequirement} />
                    <SeverityBadge severity={g.highestSeverity} />
                  </div>
                </td>
                <td className="so-small so-fix-group__counts">
                  <div className="so-fixc-table__count">{g.problemCount} problems</div>
                  <div className="so-text-muted">{g.affectedElements} elements · {g.websiteCount} website{g.websiteCount === 1 ? '' : 's'}</div>
                  {g.markedForReviewCount > 0 && <div>{g.markedForReviewCount} marked for review</div>}
                </td>
                <td>
                  <Link to={to} state={{ from }} className="so-fix-iconlink" aria-label={`View details: ${g.ruleTitle}`} title="View details">
                    <Eye size={18} />
                  </Link>
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}

export function ReviewMarksTable({ items }: { items: ReviewMarkListItem[] }) {
  const location = useLocation();
  const from = `${location.pathname}${location.search}`;
  const path = (u: string | null) => { try { return u ? new URL(u).pathname : '—'; } catch { return '—'; } };
  return (
    <div className="so-table-scroll">
      <table className="so-table" aria-label="Problems marked for review">
        <thead>
          <tr>
            <th scope="col">Problem</th><th scope="col">Website</th><th scope="col">Page</th><th scope="col">Severity</th>
            <th scope="col">Note</th><th scope="col">Marked by</th><th scope="col">Assignee</th>
          </tr>
        </thead>
        <tbody>
          {items.map((m) => (
            <tr key={m.markId}>
              <td><Link to={problemFixPath(m.source, m.findingId)} state={{ from }} className="so-finding__link">{m.ruleTitle}</Link></td>
              <td>{m.websiteName}</td>
              <td>{path(m.url)}</td>
              <td><SeverityBadge severity={m.severity} /></td>
              <td className="so-fix-notepreview">{m.notePreview ?? '—'}</td>
              <td>{m.markedBy.displayName}<div className="so-small so-text-muted">{formatDate(m.markedAt)}</div></td>
              <td>{m.assignee?.displayName ?? '—'}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

/** Numbered pages from the existing page/pageSize/totalCount. The API has no page-size parameter, so there is no rows-per-page control. */
export function FixPager({ page, pageSize, totalCount, onPage, noun = 'results', pageSizes, onPageSize }: {
  page: number; pageSize: number; totalCount: number; onPage: (p: number) => void; noun?: string;
  pageSizes?: readonly number[]; onPageSize?: (n: number) => void;
}) {
  const last = Math.max(1, Math.ceil(totalCount / pageSize));
  // Keep the bar when a page-size selector exists, so a large size can be switched back.
  if (last <= 1 && !onPageSize) return null;
  const from = (page - 1) * pageSize + 1;
  const to = Math.min(totalCount, page * pageSize);
  const start = Math.max(1, Math.min(page - 1, last - 2));
  const numbers = Array.from({ length: Math.min(3, last) }, (_, i) => start + i);
  const pageButton = (n: number) => (
    <button key={n} type="button" className={`so-prob-pg${n === page ? ' so-prob-pg--on' : ''}`} aria-current={n === page ? 'page' : undefined}
      aria-label={`Page ${n}`} onClick={() => onPage(n)}>{n}</button>
  );
  return (
    <nav className="so-pagination" aria-label="Pagination">
      <p className="so-small mb-0 so-fixc-showing" role="status" aria-live="polite">
        Showing {from} – {to} of {totalCount} {noun}<span className="visually-hidden"> · Page {page} of {last}</span>
      </p>
      <div className="so-pagination__buttons">
        {onPageSize && pageSizes && (
          <label className="so-small so-prob-pagesize">
            Rows per page:{' '}
            <select value={pageSize} onChange={(e) => onPageSize(Number(e.target.value))}>
              {(pageSizes.includes(pageSize) ? pageSizes : [...pageSizes, pageSize].sort((a, b) => a - b)).map((n) => <option key={n} value={n}>{n}</option>)}
            </select>
          </label>
        )}
        <div className="so-prob-pager">
          <button type="button" className="so-prob-pg" disabled={page <= 1} onClick={() => onPage(page - 1)} aria-label="Previous"><ChevronLeft size={16} /></button>
          {numbers[0] > 1 && pageButton(1)}
          {numbers[0] > 2 && <span className="so-pagination__gap" aria-hidden="true">…</span>}
          {numbers.map(pageButton)}
          {numbers[numbers.length - 1] < last - 1 && <span className="so-pagination__gap" aria-hidden="true">…</span>}
          {numbers[numbers.length - 1] < last && pageButton(last)}
          <button type="button" className="so-prob-pg" disabled={page >= last} onClick={() => onPage(page + 1)} aria-label="Next"><ChevronRight size={16} /></button>
        </div>
      </div>
    </nav>
  );
}
