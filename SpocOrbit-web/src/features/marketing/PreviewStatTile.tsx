import type { PreviewStat } from './platformFeaturesContent';

/** FE-MKT-004: one stat / severity tile of the Platform Features dashboard illustrations (icon, value, label). */
export function PreviewStatTile({ value, suffix, label, icon: Icon, tone }: PreviewStat) {
  return (
    <div className={`so-mkt-preview__stat so-mkt-preview__stat--${tone}`}>
      <Icon size={18} className="so-mkt-preview__stat-icon" />
      <span className="so-mkt-preview__stat-value">
        {value}
        {suffix && <small>{suffix}</small>}
      </span>
      <span className="so-mkt-preview__stat-label">{label}</span>
    </div>
  );
}
