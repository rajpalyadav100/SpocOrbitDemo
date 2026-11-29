import { useState, type KeyboardEvent } from 'react';

interface ChipInputProps {
  label: string;
  name: string;
  values: string[];
  onChange: (values: string[]) => void;
  hint?: string;
  error?: string;
  placeholder?: string;
  disabled?: boolean;
}

/** Text input that turns each entered value (Enter or comma) into a removable chip. */
export function ChipInput({ label, name, values, onChange, hint, error, placeholder, disabled }: ChipInputProps) {
  const [text, setText] = useState('');

  const commit = () => {
    const v = text.trim();
    if (v && !values.includes(v)) onChange([...values, v]);
    setText('');
  };
  const onKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'Enter' || e.key === ',') {
      e.preventDefault();
      commit();
    } else if (e.key === 'Backspace' && text === '' && values.length) {
      onChange(values.slice(0, -1));
    }
  };

  return (
    <div className="mb-3">
      <label htmlFor={name} className="so-label d-block">{label}</label>
      {values.length > 0 ? (
        <ul className="so-chips" aria-label={`${label} added`}>
          {values.map((v) => (
            <li key={v} className="so-chip">
              <span className="so-chip__text">{v}</span>
              {disabled ? null : (
                <button type="button" className="so-chip__remove" onClick={() => onChange(values.filter((x) => x !== v))} aria-label={`Remove ${v}`}>×</button>
              )}
            </li>
          ))}
        </ul>
      ) : null}
      <input
        id={name}
        name={name}
        className={`so-field ${error ? 'so-field--error' : ''}`.trim()}
        value={text}
        placeholder={placeholder}
        disabled={disabled}
        onChange={(e) => setText(e.target.value)}
        onKeyDown={onKeyDown}
        onBlur={commit}
        aria-invalid={error ? true : undefined}
        aria-describedby={error ? `${name}-error` : hint ? `${name}-hint` : undefined}
      />
      {error ? <div id={`${name}-error`} className="so-field-error">{error}</div> : hint ? <div id={`${name}-hint`} className="so-text-muted mt-1" style={{ fontSize: '0.8rem' }}>{hint}</div> : null}
    </div>
  );
}
