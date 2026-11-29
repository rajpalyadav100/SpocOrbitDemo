import { LayoutDashboard, Search, Globe, FileText, Folder, Settings, CirclePlay } from '../../components/icons';
import { AUDIT_PREVIEW } from './onPageSeoContent';
import { ScoreRing } from './ScoreRing';
import { MarketingPreviewFrame } from './MarketingPreviewFrame';

const MENU_ICONS = [LayoutDashboard, Search, Globe, FileText, Folder, Settings];

/**
 * FE-MKT-001: static "On-Page SEO Audit" dashboard illustration in the hero. Sample figures only: the inner
 * markup is hidden from assistive tech, and "Run New Audit" is a label, not a control.
 */
export function OnPageAuditPreview() {
  const p = AUDIT_PREVIEW;
  return (
    <MarketingPreviewFrame
      label="Illustrative On-Page SEO audit dashboard with sample data"
      menu={p.menu.map((label, i) => ({ label, icon: MENU_ICONS[i] }))}
      activeIndex={p.activeMenuIndex}
      title={p.title}
      site={p.site}
      headAction={
        <span className="so-mkt-preview__run">
          <CirclePlay size={11} /> {p.runLabel}
        </span>
      }
    >
      <div className="so-mkt-preview__top">
        <div className="so-mkt-preview__card so-mkt-preview__score">
          <ScoreRing score={p.score} size={112} label={p.scoreLabel} />
        </div>
        <div className="so-mkt-preview__card so-mkt-preview__severity">
          <p className="so-mkt-preview__severity-title">{p.severityTitle}</p>
          <ul>
            {p.severity.map((s) => (
              <li key={s.label} className="so-mkt-preview__severity-row">
                <span className={`so-mkt-preview__dot so-mkt-preview__dot--${s.tone}`} />
                <span className="so-mkt-preview__severity-label">{s.label}</span>
                <span className="so-mkt-preview__severity-count">{s.count}</span>
              </li>
            ))}
          </ul>
        </div>
      </div>

      <div className="so-mkt-preview__stats">
        {p.stats.map(({ value, label, icon: Icon, tone }) => (
          <div key={label} className={`so-mkt-preview__stat so-mkt-preview__stat--${tone}`}>
            <Icon size={16} className="so-mkt-preview__stat-icon" />
            <span className="so-mkt-preview__stat-value">{value}</span>
            <span className="so-mkt-preview__stat-label">{label}</span>
          </div>
        ))}
      </div>
    </MarketingPreviewFrame>
  );
}
