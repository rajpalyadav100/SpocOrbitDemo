import { useState, type KeyboardEvent } from 'react';
import { searchKeywords } from '../../../api/keywordMappingApi';
import type { KmKeyword } from '../../../types/keywordMapping';
import { useDebouncedValue, useRequest } from '../pageFacts/hooks';
import { metricText } from './lib';

// FE-ON-010: keyword search and selection (combobox). The repo had no typeahead, so this is the one selection component of the module:
// single selection for the primary keyword, multiple for secondary keywords. Suggestions come from the backend; metrics are shown only when it sends them.
// A keyword the backend does not know can still be added as typed (its metrics read "Unavailable").

const MIN_QUERY = 2;

interface Props {
  id: string;
  label: string;
  /** "primary keyword" / "secondary keyword": used in the button labels. */
  noun: string;
  mode: 'single' | 'multi';
  selected: KmKeyword[];
  onChange: (next: KmKeyword[]) => void;
  websiteId: string;
  auditId: string;
  error?: string;
  hint?: string;
  disabled?: boolean;
  /** Keywords that cannot be picked here (e.g. the primary keyword in the secondary list). */
  excluded?: string[];
}

const same = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();

export function KeywordSelector({ id, label, noun, mode, selected, onChange, websiteId, auditId, error, hint, disabled, excluded = [] }: Props) {
  const [text, setText] = useState('');
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(-1);
  const [replacing, setReplacing] = useState(false);
  const q = useDebouncedValue(text.trim(), 300);
  const searching = open && q.length >= MIN_QUERY;
  const search = useRequest(searching ? `kw|${websiteId}|${auditId}|${q}` : null, (signal) => searchKeywords(websiteId, auditId, q, signal));

  const taken = (k: string) => selected.some((s) => same(s.keyword, k)) || excluded.some((e) => same(e, k));
  const found = (search.data ?? []).filter((k) => !taken(k.keyword));
  const typed = text.trim();
  const canUseTyped = typed.length >= MIN_QUERY && !taken(typed) && !(search.data ?? []).some((k) => same(k.keyword, typed));
  const options: Array<KmKeyword & { custom?: boolean }> = [
    ...found,
    ...(canUseTyped ? [{ keyword: typed, searchVolume: null, difficulty: null, rankingPosition: null, rankingUrl: null, custom: true }] : []),
  ];

  const pick = (option: KmKeyword) => {
    // Only the keyword and its metrics are kept (not the option's UI flag).
    const kw: KmKeyword = { keyword: option.keyword, searchVolume: option.searchVolume, difficulty: option.difficulty, rankingPosition: option.rankingPosition, rankingUrl: option.rankingUrl };
    onChange(mode === 'single' ? [kw] : [...selected, kw]);
    setText('');
    setActive(-1);
    setOpen(false);
    setReplacing(false);
  };

  const onKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'ArrowDown') {
      e.preventDefault();
      setOpen(true);
      setActive((i) => Math.min(options.length - 1, i + 1));
    } else if (e.key === 'ArrowUp') {
      e.preventDefault();
      setActive((i) => Math.max(0, i - 1));
    } else if (e.key === 'Enter') {
      // Enter never submits the surrounding form from the search box.
      e.preventDefault();
      const choice = options[active] ?? (canUseTyped ? options[options.length - 1] : undefined);
      if (choice) pick(choice);
    } else if (e.key === 'Escape' && open) {
      e.stopPropagation(); // closes the list, not the dialog around it
      setOpen(false);
    }
  };

  const listId = `${id}-list`;
  const showInput = mode === 'multi' || selected.length === 0 || replacing;

  return (
    <div className="so-km__selector mb-3">
      <label htmlFor={id} className="so-label d-block">{label}</label>

      {mode === 'single' && selected.length > 0 && !replacing && (
        <div className="so-km__selected">
          <span className="so-km__tag">{selected[0].keyword}</span>
          <button type="button" className="so-km__link" disabled={disabled} onClick={() => setReplacing(true)}>Replace<span className="visually-hidden"> {noun}</span></button>
        </div>
      )}

      {mode === 'multi' && selected.length > 0 && (
        <ul className="so-km__tags" aria-label={`Selected ${noun}s`}>
          {selected.map((k) => (
            <li key={k.keyword} className="so-km__tag">
              {k.keyword}
              <button type="button" className="so-km__tag-remove" disabled={disabled} aria-label={`Remove ${noun} ${k.keyword}`} onClick={() => onChange(selected.filter((s) => s.keyword !== k.keyword))}>
                <span aria-hidden="true">×</span>
              </button>
            </li>
          ))}
        </ul>
      )}

      {showInput && (
        <>
          <input
            id={id}
            type="text"
            role="combobox"
            className={`so-field ${error ? 'so-field--error' : ''}`.trim()}
            value={text}
            disabled={disabled}
            autoComplete="off"
            placeholder={`Search ${noun}s…`}
            aria-expanded={searching && options.length > 0}
            aria-controls={listId}
            aria-autocomplete="list"
            aria-activedescendant={active >= 0 && options[active] ? `${id}-opt-${active}` : undefined}
            aria-invalid={error ? true : undefined}
            aria-describedby={error ? `${id}-error` : undefined}
            onChange={(e) => { setText(e.target.value); setOpen(true); setActive(-1); }}
            onFocus={() => setOpen(true)}
            onBlur={() => setOpen(false)}
            onKeyDown={onKeyDown}
          />
          {searching && options.length > 0 && (
            // onMouseDown keeps the input focused, so the blur handler does not close the list before the click lands.
            <ul id={listId} role="listbox" aria-label={`${label} suggestions`} className="so-km__options" onMouseDown={(e) => e.preventDefault()}>
              {options.map((o, i) => (
                <li key={o.keyword} id={`${id}-opt-${i}`} role="option" aria-selected={i === active} className={`so-km__option${i === active ? ' so-km__option--active' : ''}`} onClick={() => pick(o)}>
                  <span>{o.custom ? `Use “${o.keyword}”` : o.keyword}</span>
                  {!o.custom && (o.searchVolume !== null || o.difficulty !== null) && (
                    <span className="so-text-muted so-small">Volume {metricText(o.searchVolume)} · Difficulty {metricText(o.difficulty)}</span>
                  )}
                </li>
              ))}
            </ul>
          )}
          <p className="visually-hidden" role="status" aria-live="polite">{searching && search.loading ? 'Searching keywords.' : searching && !search.loading && options.length === 0 ? 'No keywords found.' : ''}</p>
          {searching && search.error && <div className="so-field-error">Keyword search failed. {search.error}</div>}
        </>
      )}

      {error ? <div id={`${id}-error`} className="so-field-error">{error}</div> : hint ? <div className="so-text-muted mt-1 so-small">{hint}</div> : null}
    </div>
  );
}
