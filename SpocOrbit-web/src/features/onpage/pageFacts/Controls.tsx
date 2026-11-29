import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { EllipsisVertical, Search } from '../../../components/icons';
import type { ExtractionStatus } from '../../../types/pageFacts';
import { useDebouncedValue } from './hooks';
import { safeHttpUrl, statusLabel } from './lib';

// DG-ON-003: small shared pieces of the Page Facts tabs.

/** What every tab gets: the audit context plus the URL-held filters. `update` merges a patch (undefined removes a key) and must be stable. */
export interface TabProps {
  websiteId: string;
  auditId: string;
  params: URLSearchParams;
  update: (patch: Record<string, string | undefined>) => void;
}

export const pageNumber = (params: URLSearchParams): number => Math.max(1, Math.floor(Number(params.get('page'))) || 1);

/** Search box that reports its value to the URL after a short pause. `onSearch` must be stable. */
export function SearchBox({ value, placeholder, label, onSearch }: { value: string; placeholder: string; label: string; onSearch: (q: string) => void }) {
  const [text, setText] = useState(value);
  const debounced = useDebouncedValue(text.trim(), 300);
  useEffect(() => {
    if (debounced !== value) onSearch(debounced);
    // Only a change of the typed text should push to the URL.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [debounced]);
  return (
    <label className="so-pf__search">
      <Search size={16} aria-hidden="true" />
      <input type="search" value={text} placeholder={placeholder} aria-label={label} onChange={(e) => setText(e.target.value)} />
    </label>
  );
}

export function FilterSelect({ label, value, options, onChange }: { label: string; value: string; options: ReadonlyArray<{ value: string; label: string }>; onChange: (v: string) => void }) {
  return (
    <label className="so-pf__filter">
      <span>{label}:</span>
      <select value={value} onChange={(e) => onChange(e.target.value)}>
        {options.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
      </select>
    </label>
  );
}

/** Extraction status as text plus colour. */
export function StatusChip({ status }: { status: ExtractionStatus }) {
  return <span className={`so-pf__status so-pf__status--${status.toLowerCase()}`}>{statusLabel(status)}</span>;
}

/** Long text is cut with an ellipsis; the full value is the tooltip and is reachable by keyboard focus. */
export function Trunc({ text, max = 260 }: { text: string | null | undefined; max?: number }) {
  if (!text) return <span className="so-text-muted" aria-label="Not available">—</span>;
  return <span className="so-pf__trunc" style={{ maxWidth: max }} title={text} tabIndex={0}>{text}</span>;
}

interface PaginationProps {
  page: number;
  pageSize: number;
  totalCount: number;
  noun: string;
  onPage: (n: number) => void;
}

/** Compact range + previous/next, shown at the right end of the controls row ("Showing 1–10 of 2,348  ‹ ›"). */
export function FactsPagination({ page, pageSize, totalCount, noun, onPage }: PaginationProps) {
  const last = Math.max(1, Math.ceil(totalCount / pageSize));
  const from = totalCount === 0 ? 0 : (page - 1) * pageSize + 1;
  const to = Math.min(page * pageSize, totalCount);
  return (
    <nav className="so-pf__pager" aria-label={`${noun} pagination`}>
      <p className="mb-0" role="status" aria-live="polite">
        Showing {from.toLocaleString()}–{to.toLocaleString()} of {totalCount.toLocaleString()}
        <span className="visually-hidden"> {noun}</span>
      </p>
      <button type="button" className="so-pf__pager-btn" disabled={page <= 1} onClick={() => onPage(page - 1)} aria-label="Previous page"><span aria-hidden="true">‹</span></button>
      <button type="button" className="so-pf__pager-btn" disabled={page >= last} onClick={() => onPage(page + 1)} aria-label="Next page"><span aria-hidden="true">›</span></button>
    </nav>
  );
}

/** Row "More actions" menu. Opens with fixed positioning so the table's scroll container does not clip it. */
export function RowActions({ detailTo, pageUrl, label }: { detailTo: string; pageUrl: string; label: string }) {
  const [pos, setPos] = useState<{ top: number; left: number } | null>(null);
  const external = safeHttpUrl(pageUrl);

  useEffect(() => {
    if (!pos) return;
    const close = () => setPos(null);
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') close(); };
    document.addEventListener('click', close);
    document.addEventListener('keydown', onKey);
    window.addEventListener('scroll', close, true);
    window.addEventListener('resize', close);
    return () => {
      document.removeEventListener('click', close);
      document.removeEventListener('keydown', onKey);
      window.removeEventListener('scroll', close, true);
      window.removeEventListener('resize', close);
    };
  }, [pos]);

  return (
    <>
      <button
        type="button"
        className="so-pf__icon-link"
        aria-label={`More actions for ${label}`}
        aria-haspopup="menu"
        aria-expanded={!!pos}
        onClick={(e) => {
          e.stopPropagation();
          if (pos) { setPos(null); return; }
          const r = e.currentTarget.getBoundingClientRect();
          setPos({ top: r.bottom + 4, left: Math.max(8, r.right - 190) });
        }}
      >
        <EllipsisVertical size={16} className="so-pf__rotate" />
      </button>
      {pos && (
        <ul className="so-crawl__menu so-pf__menu" role="menu" style={{ top: pos.top, left: pos.left }}>
          <li role="none"><Link role="menuitem" to={detailTo}>View details</Link></li>
          {external && <li role="none"><a role="menuitem" href={external} target="_blank" rel="noopener noreferrer">Open page in new tab</a></li>}
        </ul>
      )}
    </>
  );
}

/** Image preview that falls back to text when the URL is missing, unsafe or broken. */
export function ImageThumb({ src }: { src: string | null }) {
  const [broken, setBroken] = useState(false);
  if (!src || broken) return <span className="so-text-muted so-small">Preview unavailable</span>;
  return <img className="so-pf__thumb" src={src} alt="" loading="lazy" onError={() => setBroken(true)} />;
}
