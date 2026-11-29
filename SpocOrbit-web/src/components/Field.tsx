import type { ChangeEvent, ReactNode } from 'react';

interface FieldProps {
  label: string;
  name: string;
  value: string;
  type?: string;
  placeholder?: string;
  required?: boolean;
  disabled?: boolean;
  hint?: string;
  error?: string;
  autoComplete?: string;
  /** UTH-001: icon shown inside the input on the left (decorative). */
  icon?: ReactNode;
  /** UTH-001: keep the label for screen readers but hide it visually (placeholder-style design). */
  labelHidden?: boolean;
  /** UTH-001: control rendered inside the input on the right (e.g. a show-password toggle). */
  endAdornment?: ReactNode;
  /** UTH-001: extra element id(s) that describe the input (e.g. the password policy list). */
  describedBy?: string;
  /** FE-AUTH-FP-001: show a visual "*" after the label (decorative; `required` conveys it to assistive tech). */
  requiredMark?: boolean;
  onChange: (event: ChangeEvent<HTMLInputElement>) => void;
}

/** Labelled input with inline validation error. */
export function Field({
  label,
  name,
  value,
  type = 'text',
  placeholder,
  required,
  disabled,
  hint,
  error,
  autoComplete,
  icon,
  labelHidden,
  endAdornment,
  describedBy,
  requiredMark,
  onChange,
}: FieldProps) {
  const ariaDescribedBy = [error ? `${name}-error` : null, describedBy ?? null].filter(Boolean).join(' ') || undefined;
  const className = [
    'so-field',
    error ? 'so-field--error' : '',
    icon ? 'so-field--with-icon' : '',
    endAdornment ? 'so-field--with-end' : '',
  ]
    .filter(Boolean)
    .join(' ');

  const input = (
    <input
      id={name}
      name={name}
      type={type}
      className={className}
      value={value}
      placeholder={placeholder}
      required={required}
      disabled={disabled}
      autoComplete={autoComplete}
      aria-invalid={error ? true : undefined}
      aria-describedby={ariaDescribedBy}
      onChange={onChange}
    />
  );

  return (
    <div className="mb-3">
      <label htmlFor={name} className={labelHidden ? 'visually-hidden' : 'so-label d-block'}>
        {label}
        {requiredMark ? (
          <span className="so-field-required" aria-hidden="true">
            {' '}*
          </span>
        ) : null}
      </label>
      {icon || endAdornment ? (
        <div className="so-input-group">
          {icon ? (
            <span className="so-input-group__icon" aria-hidden="true">
              {icon}
            </span>
          ) : null}
          {input}
          {endAdornment}
        </div>
      ) : (
        input
      )}
      {error ? (
        <div id={`${name}-error`} className="so-field-error">
          {error}
        </div>
      ) : hint ? (
        <div className="so-text-muted mt-1" style={{ fontSize: '0.8rem' }}>
          {hint}
        </div>
      ) : null}
    </div>
  );
}
