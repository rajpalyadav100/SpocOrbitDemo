import { ChevronDown } from '../../components/icons';
import { MarketingPreviewFrame } from './MarketingPreviewFrame';
import { OFFPAGE_PREVIEW } from './offPageSeoContent';

// Chart geometry inside a 320×130 viewBox: plot area x 34–312, y 10 (max) – 100 (min).
const X0 = 34;
const X1 = 312;
const Y_TOP = 10;
const Y_BOTTOM = 100;

/**
 * FE-MKT-002 §2: static "Off-Page SEO Overview" dashboard illustration in the hero: backlink stats and the
 * Referring Domains Growth chart. Sample figures only; "Last 30 Days" is a label, not a filter.
 */
export function OffPageOverviewPreview() {
  const p = OFFPAGE_PREVIEW;
  const { min, max, series, yTicks, xLabels } = p.chart;
  const step = (X1 - X0) / (series.length - 1);
  const yFor = (v: number) => Y_BOTTOM - ((v - min) / (max - min)) * (Y_BOTTOM - Y_TOP);
  const pts = series.map((v, i) => [X0 + i * step, yFor(v)] as const);
  const line = pts.map(([x, y]) => `${x.toFixed(1)},${y.toFixed(1)}`).join(' ');
  const area = `${X0},${Y_BOTTOM} ${line} ${X1},${Y_BOTTOM}`;
  const labelStep = (series.length - 1) / (xLabels.length - 1);

  return (
    <MarketingPreviewFrame
      label="Illustrative Off-Page SEO overview dashboard with sample backlink data"
      menu={p.menu}
      activeIndex={p.activeMenuIndex}
      title={p.title}
      site={p.site}
      headAction={
        <span className="so-mkt-preview__range">
          {p.rangeLabel} <ChevronDown size={11} />
        </span>
      }
    >
      <div className="so-mkt-preview__stats so-mkt-preview__stats--offpage">
        {p.stats.map(({ value, label, icon: Icon, tone }) => (
          <div key={label} className={`so-mkt-preview__stat so-mkt-preview__stat--${tone}`}>
            <Icon size={18} className="so-mkt-preview__stat-icon" />
            <span className="so-mkt-preview__stat-value">{value}</span>
            <span className="so-mkt-preview__stat-label">{label}</span>
          </div>
        ))}
      </div>

      <div className="so-mkt-preview__card so-mkt-preview__growth">
        <p className="so-mkt-preview__growth-title">{p.chart.title}</p>
        <svg className="so-mkt-preview__chart" viewBox="0 0 320 130" width="320" height="130">
          <defs>
            <linearGradient id="so-mkt-rd-fill" x1="0" y1="0" x2="0" y2="1">
              <stop offset="0%" stopColor="#7410fb" stopOpacity="0.18" />
              <stop offset="100%" stopColor="#7410fb" stopOpacity="0" />
            </linearGradient>
          </defs>
          {yTicks.map((t) => (
            <g key={t}>
              <line x1={X0} x2={X1} y1={yFor(t)} y2={yFor(t)} className="so-mkt-preview__chart-grid" />
              <text x={X0 - 8} y={yFor(t) + 3} textAnchor="end" className="so-mkt-preview__chart-axis">{t}</text>
            </g>
          ))}
          <polygon points={area} fill="url(#so-mkt-rd-fill)" />
          <polyline points={line} className="so-mkt-preview__chart-line" />
          {pts.map(([x, y], i) => (
            <circle key={i} cx={x} cy={y} r="3.2" className="so-mkt-preview__chart-dot" />
          ))}
          {xLabels.map((l, i) => (
            <text key={l} x={X0 + i * labelStep * step} y={122} textAnchor="middle" className="so-mkt-preview__chart-axis">{l}</text>
          ))}
        </svg>
      </div>
    </MarketingPreviewFrame>
  );
}
