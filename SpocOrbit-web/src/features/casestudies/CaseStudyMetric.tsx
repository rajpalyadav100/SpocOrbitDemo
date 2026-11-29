import { TrendingUp } from '../../components/icons';
import type { CaseStudyMetric as Metric } from './caseStudyTypes';

/**
 * FE-CASE-001: performance metric with the green growth arrow. Variants place the arrow as in the reference:
 * `card` (featured metric cards: arrow + value, label below) and `inline` (grid cards: arrow left of value and label).
 * The arrow is decorative; the text reads "+320% Organic Traffic".
 */
export function CaseStudyMetric({ metric, variant = 'card' }: { metric: Metric; variant?: 'card' | 'inline' }) {
  return (
    <div className={`so-case-metric so-case-metric--${variant}`}>
      <span className="so-case-metric__arrow"><TrendingUp size={20} strokeWidth={2.6} /></span>
      <span className="so-case-metric__value">{metric.value}</span>
      <span className="so-case-metric__label"> {metric.label}</span>
    </div>
  );
}
