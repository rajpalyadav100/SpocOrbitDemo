import type { PreviewMenuItem } from './marketingTypes';
import { AI_WHY } from './aiGrowthContent';

/**
 * FE-MKT-003 §4: laptop with the SpocOrbit badge and a rising growth chart, surrounded by the six AI action cards.
 * Decorative; the inner markup is hidden from assistive tech.
 */
export function AiGrowthIllustration() {
  const { left, right } = AI_WHY.actions;
  const chip = ({ label, icon: Icon }: PreviewMenuItem, side: 'left' | 'right', i: number) => (
    <li key={label} className={`so-mkt-ai-why__chip so-mkt-ai-why__chip--${side}-${i + 1}`}>
      <Icon size={18} className="so-mkt-ai-why__chip-icon" />
      {label}
    </li>
  );
  return (
    <figure
      className="so-mkt-ai-why"
      aria-label={`Illustrative AI Growth Manager dashboard: ${[...left, ...right].map((a) => a.label).join(', ')}`}
    >
      <div className="so-mkt-ai-why__stage" aria-hidden="true">
        <div className="so-mkt-ai-why__laptop">
          <div className="so-mkt-ai-why__screen">
            <div className="so-mkt-ai-why__dots"><span /><span /></div>
            <div className="so-mkt-ai-why__lines"><span /><span /></div>
            <span className="so-mkt-ai-why__badge">
              <img src="/brand/spocorbit-icon.png" alt="" width={34} height={34} />
            </span>
            <svg className="so-mkt-ai-why__chart" viewBox="0 0 200 80" width="200" height="80">
              <rect x="22" y="58" width="16" height="20" rx="1.5" />
              <rect x="46" y="52" width="16" height="26" rx="1.5" />
              <rect x="70" y="56" width="16" height="22" rx="1.5" />
              <rect x="94" y="44" width="16" height="34" rx="1.5" />
              <rect x="118" y="38" width="16" height="40" rx="1.5" />
              <rect x="142" y="26" width="16" height="52" rx="1.5" />
              <rect x="166" y="14" width="16" height="64" rx="1.5" />
              <polyline points="10,62 42,46 66,52 104,32 132,36 178,8" className="so-mkt-ai-why__chart-line" />
              <polygon points="188,2 172,4 182,16" className="so-mkt-ai-why__chart-head" />
            </svg>
          </div>
          <div className="so-mkt-ai-why__base" />
        </div>
        <ul className="so-mkt-ai-why__chips">
          {left.map((a, i) => chip(a, 'left', i))}
          {right.map((a, i) => chip(a, 'right', i))}
        </ul>
      </div>
    </figure>
  );
}
