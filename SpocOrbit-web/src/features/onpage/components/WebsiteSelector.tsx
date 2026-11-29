import { useEffect, useId, useRef, useState, type KeyboardEvent } from 'react';
import { ChevronDown, Globe } from '../../../components/icons';
import type { Website } from '../../../types/website';

interface Props {
  websites: Website[];
  value: string;
  onChange: (websiteId: string) => void;
}

const pillClass = (status: string) => `so-onpage__pill so-onpage__pill--${status.toLowerCase()}`;

/** Website dropdown (listbox) showing each site's verification status as a text pill. */
export function WebsiteSelector({ websites, value, onChange }: Props) {
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(0);
  const rootRef = useRef<HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);
  const listRef = useRef<HTMLUListElement>(null);
  const base = useId();
  const labelId = `${base}-label`;
  const valueId = `${base}-value`;
  const selectedIndex = Math.max(0, websites.findIndex((w) => w.id === value));
  const selected = websites[selectedIndex];

  useEffect(() => {
    if (!open) return;
    listRef.current?.focus();
    const close = (e: MouseEvent) => {
      if (rootRef.current && !rootRef.current.contains(e.target as Node)) setOpen(false);
    };
    document.addEventListener('mousedown', close);
    return () => document.removeEventListener('mousedown', close);
  }, [open]);

  const openList = () => {
    setActive(selectedIndex);
    setOpen(true);
  };
  const choose = (i: number) => {
    setOpen(false);
    buttonRef.current?.focus();
    if (websites[i] && websites[i].id !== value) onChange(websites[i].id);
  };

  const onButtonKey = (e: KeyboardEvent) => {
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault();
      openList();
    }
  };
  const onListKey = (e: KeyboardEvent) => {
    if (e.key === 'ArrowDown') { e.preventDefault(); setActive((i) => Math.min(websites.length - 1, i + 1)); }
    else if (e.key === 'ArrowUp') { e.preventDefault(); setActive((i) => Math.max(0, i - 1)); }
    else if (e.key === 'Home') { e.preventDefault(); setActive(0); }
    else if (e.key === 'End') { e.preventDefault(); setActive(websites.length - 1); }
    else if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); choose(active); }
    else if (e.key === 'Escape') { e.stopPropagation(); setOpen(false); buttonRef.current?.focus(); }
    else if (e.key === 'Tab') setOpen(false);
  };

  if (!selected) return null;
  return (
    <div className="so-onpage__selector" ref={rootRef}>
      <span className="so-onpage__label" id={labelId}>Website</span>
      <button
        type="button"
        ref={buttonRef}
        className="so-onpage__select"
        aria-haspopup="listbox"
        aria-expanded={open}
        aria-labelledby={`${labelId} ${valueId}`}
        onClick={() => (open ? setOpen(false) : openList())}
        onKeyDown={onButtonKey}
      >
        <Globe size={16} className="so-onpage__select-icon" />
        <span id={valueId} className="so-onpage__select-value">
          <span className="so-onpage__select-name">{selected.name}</span>
          <span className={pillClass(selected.verificationStatus)}>{selected.verificationStatus}</span>
        </span>
        <ChevronDown size={16} className="so-onpage__select-chevron" />
      </button>
      {open && (
        <ul
          className="so-onpage__options"
          role="listbox"
          tabIndex={-1}
          ref={listRef}
          aria-labelledby={labelId}
          aria-activedescendant={`${base}-opt-${active}`}
          onKeyDown={onListKey}
        >
          {websites.map((w, i) => (
            <li
              key={w.id}
              id={`${base}-opt-${i}`}
              role="option"
              aria-selected={w.id === value}
              className={`so-onpage__option${i === active ? ' so-onpage__option--active' : ''}`}
              onMouseEnter={() => setActive(i)}
              onClick={() => choose(i)}
            >
              <span className="so-onpage__select-name">{w.name}</span>
              <span className={pillClass(w.verificationStatus)}>{w.verificationStatus}</span>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
