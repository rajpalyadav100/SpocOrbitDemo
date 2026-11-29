// DG-ON-016-FE: the existing `.so-switch` markup (button role="switch"), shared by the Settings sections.
// A native <button> already toggles on Space/Enter.

interface Props {
  checked: boolean;
  onChange: (checked: boolean) => void;
  /** Accessible name when no visible label is linked via `labelledBy`. */
  label?: string;
  labelledBy?: string;
  describedBy?: string;
  disabled?: boolean;
  id?: string;
}

export function SettingsSwitch({ checked, onChange, label, labelledBy, describedBy, disabled, id }: Props) {
  return (
    <button
      type="button"
      id={id}
      role="switch"
      aria-checked={checked}
      aria-label={labelledBy ? undefined : label}
      aria-labelledby={labelledBy}
      aria-describedby={describedBy}
      disabled={disabled}
      className={`so-switch${checked ? ' so-switch--on' : ''}`}
      onClick={() => onChange(!checked)}
    >
      <span className="so-switch__knob" />
    </button>
  );
}
