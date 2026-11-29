import type { ChangeEvent } from 'react';

// FE-ON-011: `Field` supports text inputs only, so the select, textarea and checkbox controls of the Recommendations forms live here. Same markup and error wiring as `Field`.

interface Base {
  label: string;
  name: string;
  disabled?: boolean;
  hint?: string;
  error?: string;
}

const Message = ({ name, error, hint }: { name: string; error?: string; hint?: string }) =>
  error ? <div id={`${name}-error`} className="so-field-error">{error}</div> : hint ? <div id={`${name}-hint`} className="so-text-muted mt-1" style={{ fontSize: '0.8rem' }}>{hint}</div> : null;

const describedBy = (name: string, error?: string, hint?: string) => (error ? `${name}-error` : hint ? `${name}-hint` : undefined);

export function SelectField({ label, name, value, options, onChange, disabled, hint, error, blank }: Base & {
  value: string;
  options: ReadonlyArray<{ value: string; label: string }>;
  onChange: (value: string) => void;
  /** Adds an empty first option (e.g. "Unassigned"). */
  blank?: string;
}) {
  return (
    <div className="mb-3">
      <label htmlFor={name} className="so-label d-block">{label}</label>
      <select id={name} name={name} className={`so-field ${error ? 'so-field--error' : ''}`.trim()} value={value} disabled={disabled}
        aria-invalid={error ? true : undefined} aria-describedby={describedBy(name, error, hint)} onChange={(e: ChangeEvent<HTMLSelectElement>) => onChange(e.target.value)}>
        {blank !== undefined && <option value="">{blank}</option>}
        {options.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
      </select>
      <Message name={name} error={error} hint={hint} />
    </div>
  );
}

export function TextAreaField({ label, name, value, onChange, disabled, hint, error, rows = 4, maxLength, placeholder }: Base & {
  value: string;
  onChange: (value: string) => void;
  rows?: number;
  /** Shows a live "n / max" counter; the limit is also enforced by the validation, not only by the browser. */
  maxLength?: number;
  placeholder?: string;
}) {
  return (
    <div className="mb-3">
      <label htmlFor={name} className="so-label d-block">{label}</label>
      <textarea id={name} name={name} rows={rows} className={`so-field ${error ? 'so-field--error' : ''}`.trim()} value={value} disabled={disabled} placeholder={placeholder}
        aria-invalid={error ? true : undefined} aria-describedby={describedBy(name, error, hint)} onChange={(e: ChangeEvent<HTMLTextAreaElement>) => onChange(e.target.value)} />
      {maxLength !== undefined && <div className="so-text-muted so-small text-end" aria-live="off">{value.length} / {maxLength}</div>}
      <Message name={name} error={error} hint={hint} />
    </div>
  );
}

export function CheckboxField({ label, name, checked, onChange, disabled, hint }: Omit<Base, 'error'> & { checked: boolean; onChange: (checked: boolean) => void }) {
  return (
    <div className="mb-3">
      <label className="so-rec__check" htmlFor={name}>
        <input id={name} name={name} type="checkbox" checked={checked} disabled={disabled} aria-describedby={hint ? `${name}-hint` : undefined} onChange={(e) => onChange(e.target.checked)} /> {label}
      </label>
      <Message name={name} hint={hint} />
    </div>
  );
}
