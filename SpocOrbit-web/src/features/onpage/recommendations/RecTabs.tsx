import { useRef, type KeyboardEvent, type ReactNode } from 'react';

// FE-ON-011: one ARIA tablist for the module tabs, the detail tabs and the form tabs (arrow, Home and End keys, roving tabindex).
// Same markup and classes as KeywordMappingTabs. The caller renders only the active panel, so an inactive tab costs no request.

interface Props<K extends string> {
  label: string;
  idPrefix: string;
  tabs: ReadonlyArray<{ key: K; label: string }>;
  active: K;
  onSelect: (key: K) => void;
  children: ReactNode;
}

export function RecTabs<K extends string>({ label, idPrefix, tabs, active, onSelect, children }: Props<K>) {
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});
  const onKeyDown = (e: KeyboardEvent) => {
    const i = tabs.findIndex((t) => t.key === active);
    let next = -1;
    if (e.key === 'ArrowRight') next = (i + 1) % tabs.length;
    else if (e.key === 'ArrowLeft') next = (i - 1 + tabs.length) % tabs.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = tabs.length - 1;
    if (next < 0) return;
    e.preventDefault();
    onSelect(tabs[next].key);
    refs.current[tabs[next].key]?.focus();
  };

  return (
    <div className="so-pf-tabs-card">
      <div className="so-pf-tabs" role="tablist" aria-label={label} onKeyDown={onKeyDown}>
        {tabs.map((t) => (
          <button key={t.key} ref={(el) => { refs.current[t.key] = el; }} type="button" role="tab" id={`${idPrefix}-tab-${t.key}`} aria-selected={t.key === active}
            aria-controls={`${idPrefix}-tabpanel`} tabIndex={t.key === active ? 0 : -1} className="so-pf-tab" onClick={() => onSelect(t.key)}>
            {t.label}
          </button>
        ))}
      </div>
      <div className="so-pf-tabpanel" role="tabpanel" id={`${idPrefix}-tabpanel`} aria-labelledby={`${idPrefix}-tab-${active}`}>
        {children}
      </div>
    </div>
  );
}
