import { useId, useState } from 'react';
import type { PerfTrendSeries } from '../../../types/performance';
import { formatShortDate, niceCeil } from '../lib';
import { PerfEmpty } from './PerfBits';

// FE-ON-012-F1: trend lines in inline SVG (no chart library). One line per series; a series is one device + measurement type + source,
// so Lab and Field are never merged. Lab is solid, Field is dashed (not colour alone). A text table follows the chart for screen readers.

const W = 600, H = 220, L = 46, R = 14, T = 10, B = 28;
const COLORS = ['#7410fb', '#0e9fb5', '#c77d00', '#1fae72', '#e03131', '#d946a8'];

const tick = (v: number): string => (v >= 10 ? String(Math.round(v)) : String(Math.round(v * 100) / 100));

interface Props {
  title: string;
  series: PerfTrendSeries[];
  /** Added to the long description, e.g. "Core Web Vitals LCP trend". */
  description?: string;
}

export function PerfTrendChart({ title, series, description }: Props) {
  const [hidden, setHidden] = useState<string[]>([]);
  const idBase = useId();
  const usable = series.filter((s) => s.points.some((p) => p.value !== null));
  const shown = usable.filter((s) => !hidden.includes(s.key));
  const dates = Array.from(new Set(usable.flatMap((s) => s.points.map((p) => p.at)))).sort();

  if (usable.length === 0 || dates.length < 2) {
    return <PerfEmpty title="Not enough history yet">Run at least two audits to see a trend.</PerfEmpty>;
  }

  const max = niceCeil(Math.max(...shown.flatMap((s) => s.points.map((p) => p.value ?? 0)), 0.01));
  const slot = (W - L - R) / (dates.length - 1);
  const x = (at: string) => L + slot * dates.indexOf(at);
  const y = (v: number) => T + (1 - v / max) * (H - T - B);
  const toggle = (key: string) => setHidden((h) => (h.includes(key) ? h.filter((k) => k !== key) : [...h, key]));
  const summary = shown.map((s) => `${s.label}: ${s.points.filter((p) => p.value !== null).map((p) => `${formatShortDate(p.at)} ${tick(p.value as number)}`).join(', ')}`).join('; ');

  return (
    <figure className="so-pp__chart">
      <figcaption className="visually-hidden">{title}</figcaption>
      <svg viewBox={`0 0 ${W} ${H}`} className="so-crawl__svg" role="img" aria-label={`${description ?? title}. ${summary || 'No series selected.'}`}>
        {[0, 1, 2, 3].map((i) => (
          <g key={i}>
            <line x1={L} x2={W - R} y1={y((max / 3) * i)} y2={y((max / 3) * i)} className="so-crawl__grid" />
            <text x={L - 6} y={y((max / 3) * i) + 4} textAnchor="end" className="so-crawl__tick">{tick((max / 3) * i)}</text>
          </g>
        ))}
        {dates.filter((_, i) => i % Math.ceil(dates.length / 8) === 0).map((d) => (
          <text key={d} x={x(d)} y={H - 8} textAnchor="middle" className="so-crawl__tick">{formatShortDate(d)}</text>
        ))}
        {shown.map((s) => {
          const color = COLORS[usable.indexOf(s) % COLORS.length];
          const pts = s.points.filter((p) => p.value !== null);
          const d = pts.map((p, i) => `${i ? 'L' : 'M'}${x(p.at).toFixed(1)},${y(p.value as number).toFixed(1)}`).join(' ');
          return (
            <g key={s.key}>
              <path d={d} fill="none" stroke={color} strokeWidth={2} strokeDasharray={s.measurementType === 'Field' ? '6 4' : undefined} />
              {pts.map((p) => (
                <circle key={p.at} cx={x(p.at)} cy={y(p.value as number)} r={3} fill={color}>
                  <title>{`${s.label} · ${formatShortDate(p.at)} · ${tick(p.value as number)}${s.unit ? ` ${s.unit}` : ''}`}</title>
                </circle>
              ))}
            </g>
          );
        })}
      </svg>
      <ul className="so-pp__legend" aria-label={`${title} series`}>
        {usable.map((s, i) => (
          <li key={s.key}>
            <label htmlFor={`${idBase}-${s.key}`}>
              <input id={`${idBase}-${s.key}`} type="checkbox" checked={!hidden.includes(s.key)} onChange={() => toggle(s.key)} />
              <span className="so-pp__swatch" style={{ background: COLORS[i % COLORS.length] }} aria-hidden="true" />
              {s.label} <span className="so-text-muted">({s.measurementType === 'Field' ? 'Field, dashed' : 'Lab, solid'})</span>
            </label>
          </li>
        ))}
      </ul>
      <table className="visually-hidden" aria-label={`${title} data`}>
        <thead><tr><th scope="col">Date</th>{usable.map((s) => <th key={s.key} scope="col">{s.label}</th>)}</tr></thead>
        <tbody>
          {dates.map((d) => (
            <tr key={d}>
              <th scope="row">{formatShortDate(d)}</th>
              {usable.map((s) => { const p = s.points.find((q) => q.at === d); return <td key={s.key}>{p && p.value !== null ? tick(p.value) : 'Unavailable'}</td>; })}
            </tr>
          ))}
        </tbody>
      </table>
    </figure>
  );
}
