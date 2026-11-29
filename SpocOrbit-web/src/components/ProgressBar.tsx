interface ProgressBarProps {
  label: string;
  percent: number;
  /** Spoken value, e.g. "32 percent, estimate". */
  valueText: string;
}

/** Determinate progress bar (FE-ON-002). The caller supplies the server's percent; nothing is computed here. */
export function ProgressBar({ label, percent, valueText }: ProgressBarProps) {
  const value = Math.max(0, Math.min(100, Math.round(percent)));
  return (
    <div
      className="so-progress"
      role="progressbar"
      aria-label={label}
      aria-valuemin={0}
      aria-valuemax={100}
      aria-valuenow={value}
      aria-valuetext={valueText}
    >
      <div className="so-progress__fill" style={{ width: `${value}%` }} />
    </div>
  );
}
