import { useState, type ChangeEvent } from 'react';
import { Field } from './Field';
import { Eye, EyeOff, Lock } from './icons';

interface PasswordFieldProps {
  label: string;
  name: string;
  value: string;
  autoComplete: 'current-password' | 'new-password';
  placeholder?: string;
  error?: string;
  /** FE-LOGIN-001: marks the input as required for assistive tech. */
  required?: boolean;
  /** FE-AUTH-RP-001: visual "*" after the label (passed to Field; pair with `required`). */
  requiredMark?: boolean;
  labelHidden?: boolean;
  describedBy?: string;
  onChange: (event: ChangeEvent<HTMLInputElement>) => void;
}

/** UTH-001: password input with a lock icon and a keyboard-accessible show/hide toggle. */
export function PasswordField({ label, name, ...rest }: PasswordFieldProps) {
  const [visible, setVisible] = useState(false);
  const what = label.toLowerCase();

  return (
    <Field
      {...rest}
      label={label}
      name={name}
      type={visible ? 'text' : 'password'}
      icon={<Lock size={18} />}
      endAdornment={
        <button
          type="button"
          className="so-input-group__toggle"
          aria-label={visible ? `Hide ${what}` : `Show ${what}`}
          aria-pressed={visible}
          aria-controls={name}
          onClick={() => setVisible((v) => !v)}
        >
          {visible ? <EyeOff size={18} /> : <Eye size={18} />}
        </button>
      }
    />
  );
}
