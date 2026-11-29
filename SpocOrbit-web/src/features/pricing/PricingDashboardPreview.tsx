import { ChainLink, ShieldCheck, TrendingUp, TriangleAlert, type IconComponent } from '../../components/icons';
import { MarketingPreviewFrame } from '../marketing/MarketingPreviewFrame';
import { PRICING_PREVIEW as P } from './pricingContent';

const W = 300;
const H = 110;
const PAD_X = 10;
const PAD_TOP = 8;
const PAD_BOTTOM = 18;

const STATS: { value: string; small?: string; label: string; icon: IconComponent; tone: string }[] = [
  { value: '92', small: '/100', label: 'SEO Score', icon: ShieldCheck, tone: 'success' },
  { value: '1,254', label: 'Backlinks', icon: ChainLink, tone: 'accent' },
  { value: '48', label: 'Issues', icon: TriangleAlert, tone: 'danger' },
  { value: '+36%', label: 'Traffic', icon: TrendingUp, tone: 'success' },
];

/**
 * FE-PRICE-001 §2: laptop illustration in the pricing hero: dashboard frame (shared with the feature pages),
 * "SEO Growth" line chart (inline SVG) and four sample stats. Illustrative values only, never live data.
 */
export function PricingDashboardPreview() {
  const step = (W - PAD_X * 2) / (P.series.length - 1);
  const y = (v: number) => PAD_TOP + (1 - v / 100) * (H - PAD_TOP - PAD_BOTTOM);
  const points = P.series.map((v, i) => `${PAD_X + i * step},${y(v)}`).join(' ');

  return (
    <div className="so-pricing-laptop">
      <div className="so-pricing-laptop__screen">
        <MarketingPreviewFrame label={P.label} menu={P.menu} activeIndex={-1} title={P.title} site="" headAction={null}>
          <div className="so-mkt-preview__card so-pricing-preview__chart-card">
            <svg className="so-mkt-preview__chart" viewBox={`0 0 ${W} ${H}`} width={W} height={H}>
              {[0, 1, 2, 3].map((i) => {
                const gy = PAD_TOP + (i * (H - PAD_TOP - PAD_BOTTOM)) / 3;
                return <line key={i} className="so-mkt-preview__chart-grid" x1={PAD_X} x2={W - PAD_X} y1={gy} y2={gy} />;
              })}
              <polyline className="so-mkt-preview__chart-line" points={points} />
              {P.series.map((v, i) => (
                <circle key={P.months[i]} className="so-mkt-preview__chart-dot" cx={PAD_X + i * step} cy={y(v)} r={2.6} />
              ))}
              {P.months.map((m, i) => (
                <text key={m} className="so-mkt-preview__chart-axis" x={PAD_X + i * step} y={H - 4} textAnchor="middle">{m}</text>
              ))}
            </svg>
          </div>
          <div className="so-mkt-preview__stats so-pricing-preview__stats">
            {STATS.map(({ value, small, label, icon: Icon, tone }) => (
              <div key={label} className={`so-mkt-preview__stat so-mkt-preview__stat--${tone}`}>
                <Icon size={16} className="so-mkt-preview__stat-icon" />
                <span className="so-mkt-preview__stat-value">{value}{small && <small>{small}</small>}</span>
                <span className="so-mkt-preview__stat-label">{label}</span>
              </div>
            ))}
          </div>
        </MarketingPreviewFrame>
      </div>
      <div className="so-pricing-laptop__base" aria-hidden="true" />
    </div>
  );
}
