import { useState } from 'react';

// DG-ON-003: collapsible JSON tree. Values render as text only (React escapes them), never as HTML.

function Primitive({ value }: { value: unknown }) {
  if (typeof value === 'string') return <span className="so-pf-json__str">"{value}"</span>;
  if (value === null) return <span className="so-pf-json__nil">null</span>;
  return <span className="so-pf-json__num">{String(value)}</span>;
}

function Node({ name, value, depth }: { name?: string; value: unknown; depth: number }) {
  const [open, setOpen] = useState(depth < 2);
  const isObject = typeof value === 'object' && value !== null;
  const label = name === undefined ? null : <span className="so-pf-json__key">{name}: </span>;
  if (!isObject) return <div className="so-pf-json__row">{label}<Primitive value={value} /></div>;

  const entries: Array<[string, unknown]> = Array.isArray(value) ? value.map((v, i) => [String(i), v]) : Object.entries(value as Record<string, unknown>);
  const summary = Array.isArray(value) ? `[${entries.length}]` : `{${entries.length}}`;
  return (
    <div className="so-pf-json__row">
      <button type="button" className="so-pf-json__toggle" aria-expanded={open} aria-label={`${open ? 'Collapse' : 'Expand'} ${name ?? 'root'}`} onClick={() => setOpen((o) => !o)}>
        <span aria-hidden="true">{open ? '▾' : '▸'}</span>
      </button>
      {label}<span className="so-text-muted">{summary}</span>
      {open && (
        <div className="so-pf-json__children">
          {entries.map(([k, v]) => <Node key={k} name={k} value={v} depth={depth + 1} />)}
        </div>
      )}
    </div>
  );
}

export function JsonViewer({ value }: { value: unknown }) {
  return <div className="so-pf-json" role="group" aria-label="Structured data JSON"><Node value={value} depth={0} /></div>;
}
