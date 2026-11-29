import { useEffect, useRef, useState, type KeyboardEvent as ReactKeyboardEvent, type RefObject } from 'react';
import { Button } from '../../../components/Button';
import { ChevronDown, Search } from '../../../components/icons';
import type { ProblemFilterOptions } from '../../../types/problems';
import { PROBLEM_COPY } from '../copy';
import { changeLabel } from '../lib/labels';
import { workflowStatusLabel } from '../../verification/lib';
import {
  CHANGE_STATUSES, DEFAULT_CHANGE, SEARCH_MAX, SEARCH_MIN, SEVERITIES, SOURCES, WORKFLOW_STATUSES,
  showsReviewType, type ProblemQuery,
} from '../lib/problemSearch';

type Patch = Partial<ProblemQuery>;

const toggle = <T,>(list: T[], v: T): T[] => (list.includes(v) ? list.filter((x) => x !== v) : [...list, v]);
const sourceText = (s: string) => (s === 'Seo' ? 'SEO' : s);

/** Search box: label "Search problems"; the page debounces and ignores input shorter than 2 characters. */
export function ProblemSearchInput({ value, onChange, inputRef }: { value: string; onChange: (v: string) => void; inputRef: RefObject<HTMLInputElement> }) {
  const short = value.trim().length > 0 && value.trim().length < SEARCH_MIN;
  return (
    <div className="so-prob-search">
      <label htmlFor="problem-search" className="visually-hidden">Search problems</label>
      <Search size={16} className="so-prob-search__icon" />
      <input
        id="problem-search"
        ref={inputRef}
        type="search"
        className="form-control"
        placeholder="Page URL, problem or website"
        maxLength={SEARCH_MAX}
        value={value}
        onChange={(e) => onChange(e.target.value)}
        aria-describedby={short ? 'problem-search-hint' : undefined}
      />
      {short && <span id="problem-search-hint" className="so-text-muted so-small">{PROBLEM_COPY.searchHint}</span>}
    </div>
  );
}

interface ControlsProps {
  query: ProblemQuery;
  options: ProblemFilterOptions | null;
  onChange: (patch: Patch) => void;
  idPrefix: string;
}

/** The filter controls, shared by the side panel (applies immediately) and the dialog (applies on Apply). */
export function FilterControls({ query, options, onChange, idPrefix }: ControlsProps) {
  const [websiteSearch, setWebsiteSearch] = useState('');
  const websites = (options?.websites ?? []).filter((w) => w.name.toLowerCase().includes(websiteSearch.trim().toLowerCase())).slice(0, 50);
  const showResolved = query.change.includes('Resolved');
  const rules = options?.rules ?? [];
  const ruleGroups = [...new Set(rules.map((r) => r.category))];
  const chip = (pressed: boolean, label: string, onClick: () => void) => (
    <button type="button" key={label} className={`so-prob-chip${pressed ? ' so-prob-chip--on' : ''}`} aria-pressed={pressed} onClick={onClick}>
      {label}
    </button>
  );

  return (
    <div className="so-prob-filters">
      <fieldset>
        <legend>Website</legend>
        <label htmlFor={`${idPrefix}-website-search`} className="visually-hidden">Search websites</label>
        <div className="so-prob-wsearch">
          <Search size={15} className="so-prob-search__icon" />
          <input id={`${idPrefix}-website-search`} type="search" className="form-control form-control-sm" placeholder="Search websites"
            value={websiteSearch} onChange={(e) => setWebsiteSearch(e.target.value)} />
          <ChevronDown size={16} className="so-prob-wsearch__caret" />
        </div>
        <ul className="so-a11y-plainlist so-prob-filters__list">
          {websites.map((w) => (
            <li key={w.websiteId}>
              <label>
                <input type="checkbox" checked={query.websiteId.includes(w.websiteId)}
                  onChange={() => onChange({ websiteId: toggle(query.websiteId, w.websiteId) })} />{' '}
                {w.name}{w.isArchived ? ' (archived)' : ''}
              </label>
            </li>
          ))}
        </ul>
      </fieldset>

      <fieldset>
        <legend>Category</legend>
        {SOURCES.map((s) => chip(query.category.includes(s), sourceText(s), () => onChange({ category: toggle(query.category, s) })))}
      </fieldset>

      <fieldset>
        <legend>Severity</legend>
        {SEVERITIES.map((s) => (
          <label key={s} className="so-prob-filters__check">
            <input type="checkbox" checked={query.severity.includes(s)} onChange={() => onChange({ severity: toggle(query.severity, s) })} /> {s}
          </label>
        ))}
      </fieldset>

      <fieldset>
        <legend>Change</legend>
        <p className="visually-hidden">{query.change.length === 0 ? 'Current problems (Resolved hidden)' : 'Selected changes only'}</p>
        {CHANGE_STATUSES.map((c) => chip(query.change.includes(c), changeLabel(c), () => onChange({ change: toggle(query.change, c) })))}
        <label className="so-prob-filters__resolved">
          <input type="checkbox" checked={showResolved}
            onChange={() => onChange({ change: showResolved ? [] : [...DEFAULT_CHANGE, 'Resolved'] })} />{' '}
          Show resolved
        </label>
      </fieldset>

      <details className="so-prob-sec" open={query.status.length > 0}>
        <summary>Workflow status</summary>
        <div role="group" aria-label="Workflow status">
          {WORKFLOW_STATUSES.map((s) => (
            <label key={s} className="so-prob-filters__check">
              <input type="checkbox" checked={query.status.includes(s)} onChange={() => onChange({ status: toggle(query.status, s) })} /> {workflowStatusLabel(s)}
            </label>
          ))}
        </div>
      </details>

      <details className="so-prob-sec" open={query.ruleCode.length > 0}>
        <summary>Rule</summary>
        <label htmlFor={`${idPrefix}-rule`} className="visually-hidden">Rule</label>
        <select id={`${idPrefix}-rule`} className="form-select form-select-sm" value=""
          onChange={(e) => e.target.value && onChange({ ruleCode: [...new Set([...query.ruleCode, e.target.value])] })}>
          <option value="">Add a rule…</option>
          {ruleGroups.map((g) => (
            <optgroup key={g} label={sourceText(g)}>
              {rules.filter((r) => r.category === g).map((r) => <option key={r.ruleCode} value={r.ruleCode}>{r.title}</option>)}
            </optgroup>
          ))}
        </select>
      </details>

      {showsReviewType(query) && (
        <details className="so-prob-sec" open={!!query.reviewType}>
          <summary>Review type</summary>
          <label htmlFor={`${idPrefix}-review`} className="visually-hidden">Review type</label>
          <select id={`${idPrefix}-review`} className="form-select form-select-sm" value={query.reviewType ?? ''}
            onChange={(e) => onChange({ reviewType: (e.target.value || undefined) as ProblemQuery['reviewType'] })}>
            <option value="">All</option>
            <option value="Automated">Automated</option>
            <option value="NeedsReview">Needs review</option>
          </select>
        </details>
      )}
    </div>
  );
}

/** Removable chips for every active filter, plus Clear all. */
export function ActiveFilterChips({ query, options, onChange, onClearAll }: {
  query: ProblemQuery; options: ProblemFilterOptions | null; onChange: (patch: Patch) => void; onClearAll: () => void;
}) {
  const siteName = (id: string) => options?.websites.find((w) => w.websiteId === id)?.name ?? 'Website';
  const ruleName = (code: string) => options?.rules.find((r) => r.ruleCode === code)?.title ?? code;
  const items: Array<{ label: string; remove: Patch }> = [
    ...query.websiteId.map((v) => ({ label: `Website: ${siteName(v)}`, remove: { websiteId: query.websiteId.filter((x) => x !== v) } })),
    ...query.category.map((v) => ({ label: `Category: ${sourceText(v)}`, remove: { category: query.category.filter((x) => x !== v) } })),
    ...query.severity.map((v) => ({ label: `Severity: ${v}`, remove: { severity: query.severity.filter((x) => x !== v) } })),
    ...query.change.map((v) => ({ label: `Change: ${changeLabel(v)}`, remove: { change: query.change.filter((x) => x !== v) } })),
    ...query.status.map((v) => ({ label: `Status: ${workflowStatusLabel(v)}`, remove: { status: query.status.filter((x) => x !== v) } })),
    ...query.ruleCode.map((v) => ({ label: `Rule: ${ruleName(v)}`, remove: { ruleCode: query.ruleCode.filter((x) => x !== v) } })),
    ...(query.reviewType ? [{ label: `Review: ${query.reviewType === 'NeedsReview' ? 'Needs review' : 'Automated'}`, remove: { reviewType: undefined } }] : []),
    ...(query.q ? [{ label: `Search: ${query.q}`, remove: { q: '' } }] : []),
  ];
  if (items.length === 0) return null;
  return (
    <ul className="so-a11y-plainlist so-prob-active" aria-label="Active filters">
      {items.map((i) => (
        <li key={i.label}>
          <button type="button" className="so-prob-chip so-prob-chip--on" onClick={() => onChange(i.remove)} aria-label={`Remove filter ${i.label}`}>
            {i.label} <span aria-hidden="true">×</span>
          </button>
        </li>
      ))}
      <li><Button type="button" onClick={onClearAll}>Clear all</Button></li>
    </ul>
  );
}

const FOCUSABLE = 'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), [tabindex]:not([tabindex="-1"])';

/** Full-screen filters dialog for narrow screens: focus trap, Esc closes, focus returns to the trigger. */
export function ProblemFiltersDialog({ query, options, onApply, onClose }: {
  query: ProblemQuery; options: ProblemFilterOptions | null; onApply: (draft: ProblemQuery) => void; onClose: () => void;
}) {
  const [draft, setDraft] = useState(query);
  const ref = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const trigger = document.activeElement as HTMLElement | null;
    ref.current?.focus();
    return () => trigger?.focus();
  }, []);

  const onKeyDown = (e: ReactKeyboardEvent) => {
    if (e.key === 'Escape') {
      e.stopPropagation();
      onClose();
      return;
    }
    if (e.key !== 'Tab' || !ref.current) return;
    const els = Array.from(ref.current.querySelectorAll<HTMLElement>(FOCUSABLE));
    if (els.length === 0) return;
    const first = els[0];
    const last = els[els.length - 1];
    if (e.shiftKey && (document.activeElement === first || document.activeElement === ref.current)) { e.preventDefault(); last.focus(); }
    else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
  };

  return (
    <div className="so-prob-dialog" role="dialog" aria-modal="true" aria-labelledby="problem-filters-title" tabIndex={-1} ref={ref} onKeyDown={onKeyDown}>
      <div className="so-prob-dialog__head">
        <h2 id="problem-filters-title" className="so-card__title mb-0">Filters</h2>
        <Button type="button" onClick={onClose} aria-label="Close filters">Close</Button>
      </div>
      <div className="so-prob-dialog__body">
        <FilterControls query={draft} options={options} idPrefix="dialog" onChange={(p) => setDraft((d) => ({ ...d, ...p }))} />
      </div>
      <div className="so-prob-dialog__foot">
        <Button type="button" onClick={() => setDraft((d) => ({ ...d, websiteId: [], category: [], severity: [], change: [], status: [], ruleCode: [], reviewType: undefined }))}>Clear</Button>
        <Button type="button" variant="primary" onClick={() => onApply(draft)}>Apply</Button>
      </div>
    </div>
  );
}
