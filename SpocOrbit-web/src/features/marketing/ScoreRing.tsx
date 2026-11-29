const R = 42;
const C = 2 * Math.PI * R;

/** FE-MKT-001: decorative "92/100" score ring (green arc on a pale track). Text scales with `size`. */
export function ScoreRing({ score, size, label }: { score: number; size: number; label?: string }) {
  const offset = C * (1 - Math.min(Math.max(score, 0), 100) / 100);
  return (
    <div className="so-mkt-ring" style={{ width: size, height: size, fontSize: size / 7 }}>
      <svg viewBox="0 0 100 100" width={size} height={size} aria-hidden="true">
        <circle cx="50" cy="50" r={R} className="so-mkt-ring__track" />
        <circle
          cx="50" cy="50" r={R}
          className="so-mkt-ring__arc"
          strokeDasharray={C.toFixed(2)}
          strokeDashoffset={offset.toFixed(2)}
          transform="rotate(-90 50 50)"
        />
      </svg>
      <span className="so-mkt-ring__text">
        <span className="so-mkt-ring__score">{score}<small>/100</small></span>
        {label && <span className="so-mkt-ring__label">{label}</span>}
      </span>
    </div>
  );
}
