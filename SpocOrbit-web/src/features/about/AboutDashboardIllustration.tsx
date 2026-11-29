import { MarketingPreviewFrame } from '../marketing/MarketingPreviewFrame';
import { ScoreRing } from '../marketing/ScoreRing';
import { HEALTH_PREVIEW as P } from './aboutContent';

const W = 220;
const H = 110;
const PAD = 8;

/**
 * FE-ABOUT-001 §4: laptop "Website Health" illustration (shared dashboard frame, SEO score ring, organic traffic
 * line, four sample tiles) on a purple shape, with a potted plant. Illustrative values only, never live data.
 * The laptop body reuses the FE-PRICE-001 `so-pricing-laptop` styles.
 */
export function AboutDashboardIllustration() {
  const step = (W - PAD * 2) / (P.series.length - 1);
  const y = (v: number) => PAD + (1 - v / 100) * (H - PAD * 2);
  const points = P.series.map((v, i) => `${PAD + i * step},${y(v)}`).join(' ');
  const last = P.series.length - 1;

  return (
    <div className="so-about-health">
      <span className="so-about-health__shape" aria-hidden="true" />
      <div className="so-pricing-laptop so-about-health__laptop">
        <div className="so-pricing-laptop__screen">
          <MarketingPreviewFrame label={P.label} menu={P.menu} activeIndex={-1} title={P.title} site="" headAction={null}>
            <div className="so-about-health__top">
              <div className="so-mkt-preview__card so-mkt-preview__score">
                <ScoreRing score={P.score} size={92} label={P.scoreLabel} />
              </div>
              <div className="so-mkt-preview__card">
                <svg className="so-mkt-preview__chart" viewBox={`0 0 ${W} ${H}`} width={W} height={H}>
                  {[0, 1, 2, 3].map((i) => {
                    const gy = PAD + (i * (H - PAD * 2)) / 3;
                    return <line key={i} className="so-mkt-preview__chart-grid" x1={PAD} x2={W - PAD} y1={gy} y2={gy} />;
                  })}
                  <polyline className="so-mkt-preview__chart-line" points={points} />
                  <circle className="so-mkt-preview__chart-dot" cx={PAD + last * step} cy={y(P.series[last])} r={3} />
                </svg>
              </div>
            </div>
            <div className="so-mkt-preview__stats">
              {P.tiles.map(({ value, label, icon: Icon, tone }) => (
                <div key={label} className={`so-mkt-preview__stat so-mkt-preview__stat--${tone}`}>
                  <Icon size={14} className="so-mkt-preview__stat-icon" />
                  <span className="so-mkt-preview__stat-value">{value}</span>
                  <span className="so-mkt-preview__stat-label">{label}</span>
                </div>
              ))}
            </div>
          </MarketingPreviewFrame>
        </div>
        <div className="so-pricing-laptop__base" aria-hidden="true" />
      </div>
      <svg className="so-about-health__plant" viewBox="0 0 80 130" width="80" height="130" aria-hidden="true">
        <path className="so-about-health__leaf" d="M40 80 C18 70 8 46 14 22 C34 34 44 56 40 80 Z" />
        <path className="so-about-health__leaf so-about-health__leaf--dark" d="M40 82 C62 70 72 44 64 18 C46 32 36 56 40 82 Z" />
        <path className="so-about-health__leaf" d="M40 84 C36 60 38 34 42 8 C52 30 50 60 40 84 Z" />
        <path className="so-about-health__pot" d="M18 86 H62 L56 128 H24 Z" />
      </svg>
    </div>
  );
}
