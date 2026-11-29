import type { ReactNode } from 'react';
import type { PerfMeasurement, PerfMetric, PerfPriority, PerfRating } from '../../../types/performance';
import { formatDateTime } from '../lib';
import { ORIGIN_NOTE, RATING_LABEL, contextText, isOriginData, isUnavailable, metricValueText, perfLabel, ratingOf, unavailableText } from './lib';

// FE-ON-012-F1: small shared pieces. Rating, priority and Lab/Field are always text (with a glyph), never colour alone,
// and a missing value reads "Unavailable", never 0.

// PageSpeed Insights shapes: circle = good, square = needs improvement, triangle = poor.
const GLYPH: Record<PerfRating, string> = { Good: '●', NeedsImprovement: '■', Poor: '▲' };
const ratingClass = (r: PerfRating | null): string => (r ? r.toLowerCase() : 'none');

export function RatingChip({ rating }: { rating: PerfRating | null | undefined }) {
  if (!rating) return <span className="so-pp__chip so-pp__chip--none">No rating</span>;
  return (
    <span className={`so-pp__chip so-pp__chip--${rating.toLowerCase()}`}>
      <span aria-hidden="true">{GLYPH[rating]}</span> {RATING_LABEL[rating]}
    </span>
  );
}

export function PriorityChip({ value }: { value: PerfPriority }) {
  return <span className={`so-pp__chip so-pp__chip--prio-${value.toLowerCase()}`}>{value}</span>;
}

/** Lab (simulated test) and Field (real users) are different measurements; the badge says which, in words. */
export function MeasurementBadge({ type }: { type: PerfMeasurement | null | undefined }) {
  if (!type) return <span className="so-text-muted">—</span>;
  return <span className={`so-pp__type so-pp__type--${type.toLowerCase()}`}>{type === 'Lab' ? 'Lab' : 'Field'}<span className="visually-hidden">{type === 'Lab' ? ' (simulated test)' : ' (real users)'}</span></span>;
}

/** Table cell for one metric value. */
export function MetricCell({ metric }: { metric: PerfMetric | null | undefined }) {
  if (isUnavailable(metric)) return <span className="so-pp__na" title={unavailableText(metric)}>Unavailable</span>;
  return <span className={`so-pp__num so-pp__rated--${ratingClass(ratingOf(metric))}`}>{metricValueText(metric)}</span>;
}

export function PerfEmpty({ title, children }: { title: string; children?: ReactNode }) {
  return <div className="so-empty"><div className="so-empty__title">{title}</div>{children && <div className="so-text-muted">{children}</div>}</div>;
}

export const PerfSkeleton = ({ label }: { label: string }) => <div className="so-skeleton" role="status" aria-label={label} />;

/** One summary card: value, rating, source, device, Lab/Field and timestamp. Unavailable metrics keep the card and explain why. */
export function MetricCard({ label, metric, loading }: { label: string; metric: PerfMetric | null | undefined; loading?: boolean }) {
  if (loading) return <div className="so-pp__metric"><div className="so-skeleton" role="status" aria-label={`Loading ${label}`} /></div>;
  const na = isUnavailable(metric);
  const rating = ratingOf(metric);
  return (
    <div className="so-pp__metric" role="group" aria-label={label}>
      <div className="so-pp__metric-label">{label}</div>
      <div className={`so-pp__metric-value${na ? ' so-pp__metric-value--na' : ` so-pp__rated--${ratingClass(rating)}`}`}>{metricValueText(metric)}</div>
      {na ? (
        <div className="so-text-muted so-small">{unavailableText(metric)}</div>
      ) : (
        <>
          <RatingChip rating={rating} />
          <div className="so-small so-text-muted">{metric ? contextText(metric) : ''}</div>
          {isOriginData(metric) && <div className="so-small so-text-muted">{ORIGIN_NOTE}</div>}
          <div className="so-small so-text-muted">
            <MeasurementBadge type={metric?.measurementType} /> {metric?.measuredAt ? `Measured ${formatDateTime(metric.measuredAt)}` : ''}
          </div>
        </>
      )}
    </div>
  );
}

/** Score ring, drawn like UrlStatusDonut (circumference 100). The score and its rating come from the server. */
export function ScoreGauge({ metric }: { metric: PerfMetric | null | undefined }) {
  const na = isUnavailable(metric);
  const score = na ? 0 : Math.round(Math.max(0, Math.min(100, metric!.value!)));
  const rating = na ? null : ratingOf(metric);
  return (
    <div className={`so-pp__gauge so-pp__gauge--${ratingClass(rating)}`} role="img" aria-label={na ? 'Performance score: Unavailable' : `Performance score ${score} out of 100, ${rating ? RATING_LABEL[rating] : 'not rated'}`}>
      <svg viewBox="0 0 42 42" aria-hidden="true">
        <circle cx="21" cy="21" r="15.9155" className="so-pp__gauge-track" />
        {!na && <circle cx="21" cy="21" r="15.9155" className="so-pp__gauge-arc" strokeDasharray={`${score} ${100 - score}`} strokeDashoffset="25" />}
        <text x="21" y="22.5" textAnchor="middle" className="so-pp__gauge-text">{na ? 'N/A' : score}</text>
      </svg>
      {rating && <RatingChip rating={rating} />}
      {na && <span className="so-pp__na">Unavailable</span>}
    </div>
  );
}

/** "Mobile (Lab) · PageSpeed" style label for a table column heading or legend. */
export const seriesName = (device: string | null, type: string | null, source: string | null): string =>
  [device, type ? `(${type})` : null, source ? perfLabel(source) : null].filter(Boolean).join(' ') || 'Series';
