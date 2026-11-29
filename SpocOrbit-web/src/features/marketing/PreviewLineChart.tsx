// Plot area inside a 320×120 viewBox.
const X0 = 8;
const X1 = 312;
const Y_TOP = 10;
const Y_BOTTOM = 108;
const GRID = [0.25, 0.5, 0.75];
// FE-MKT-005: plot area when axis labels are shown (room for the Y labels on the left and X labels below).
const AXIS_X0 = 40;
const AXIS_Y_BOTTOM = 100;

interface Props {
  id: string;
  series: number[];
  /** FE-MKT-005: optional month labels under the points (one per value). */
  xLabels?: string[];
  /** FE-MKT-005: optional Y axis, bottom to top; the plot then scales from 0 to `max` and draws a grid line per label. */
  yAxis?: { labels: string[]; max: number };
}

/**
 * FE-MKT-004: decorative rising line chart (grid, lavender fill, line, dots) used by the Platform Features dashboard
 * illustrations. `id` must be unique on the page (gradient reference). Sample data only.
 * FE-MKT-005: optional axis labels (Sample SEO Report); without them the chart renders exactly as before.
 */
export function PreviewLineChart({ id, series, xLabels, yAxis }: Props) {
  const x0 = yAxis ? AXIS_X0 : X0;
  const yBottom = xLabels ? AXIS_Y_BOTTOM : Y_BOTTOM;
  const max = yAxis ? yAxis.max : Math.max(...series);
  const min = yAxis ? 0 : Math.min(...series);
  const step = (X1 - x0) / (series.length - 1);
  const yFor = (v: number) => yBottom - ((v - min) / (max - min || 1)) * (yBottom - Y_TOP);
  const pts = series.map((v, i) => [x0 + i * step, yFor(v)] as const);
  const line = pts.map(([x, y]) => `${x.toFixed(1)},${y.toFixed(1)}`).join(' ');
  const area = `${x0},${yBottom} ${line} ${X1},${yBottom}`;
  const grid = yAxis
    ? yAxis.labels.map((_, i) => yBottom - (i / (yAxis.labels.length - 1)) * (yBottom - Y_TOP))
    : GRID.map((g) => Y_TOP + g * (yBottom - Y_TOP));
  return (
    <svg className="so-mkt-preview__chart" viewBox="0 0 320 120" width="320" height="120">
      <defs>
        <linearGradient id={id} x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="#7410fb" stopOpacity="0.22" />
          <stop offset="100%" stopColor="#7410fb" stopOpacity="0" />
        </linearGradient>
      </defs>
      {grid.map((y) => (
        <line key={y} x1={x0} x2={X1} y1={y} y2={y} className="so-mkt-preview__chart-grid" />
      ))}
      {yAxis?.labels.map((l, i) => (
        <text key={l} x={x0 - 8} y={grid[i] + 3} textAnchor="end" className="so-mkt-preview__chart-axis">{l}</text>
      ))}
      {xLabels?.map((l, i) => (
        <text key={l} x={x0 + i * step} y={116} textAnchor="middle" className="so-mkt-preview__chart-axis">{l}</text>
      ))}
      <polygon points={area} fill={`url(#${id})`} />
      <polyline points={line} className="so-mkt-preview__chart-line" />
      {pts.map(([x, y], i) => (
        <circle key={i} cx={x} cy={y} r={i === pts.length - 1 ? 4 : 2.8} className="so-mkt-preview__chart-dot" />
      ))}
    </svg>
  );
}
