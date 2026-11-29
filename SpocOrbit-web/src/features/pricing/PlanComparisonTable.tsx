import { memo } from 'react';
import { Check } from '../../components/icons';
import type { Plan } from '../../types/billing';
import type { ComparisonCell, ComparisonRow, PricingPlanContent } from './pricingContent';
import { formatCount, planLimit } from './pricingLib';

interface Props {
  title: string;
  featureHeader: string;
  rows: ComparisonRow[];
  /** Columns in display order, each with its catalog plan when loaded. */
  columns: { content: PricingPlanContent; plan?: Plan }[];
}

/** The catalog value for a row, or the approved copy when the catalog has no value for it. */
function cellValue(row: ComparisonRow, plan: Plan | undefined, index: number): ComparisonCell {
  const fallback = row.fallback[index];
  if (!row.featureCode) return fallback;
  const limit = planLimit(plan, row.featureCode);
  if (limit === undefined) return fallback;
  if (row.kind === 'switch') return limit !== false;
  if (limit === false) return false;
  if (limit === null) return 'Unlimited';
  return row.upTo && limit > 1 ? `Up to ${formatCount(limit)}` : formatCount(limit);
}

function Cell({ value }: { value: ComparisonCell }) {
  if (value === true) {
    return (
      <>
        <Check size={20} strokeWidth={3} className="so-pricing-compare__check" />
        <span className="visually-hidden">Included</span>
      </>
    );
  }
  if (value === false) {
    return (
      <>
        <span className="so-pricing-compare__dash" aria-hidden="true">–</span>
        <span className="visually-hidden">Not included</span>
      </>
    );
  }
  return <>{value}</>;
}

/**
 * FE-PRICE-001 §5: plan comparison table. Rows with an entitlement code read the catalog; the popular plan's column is
 * highlighted. Scrolls horizontally on narrow screens (keyboard-scrollable region, sticky feature column).
 */
function PlanComparisonTableImpl({ title, featureHeader, rows, columns }: Props) {
  return (
    <div className="so-pricing-compare__scroll" role="region" aria-label={`${title} (scrolls horizontally)`} tabIndex={0}>
      <table className="so-pricing-compare__table" aria-label={title}>
        <thead>
          <tr>
            <th scope="col">{featureHeader}</th>
            {columns.map(({ content, plan }) => (
              <th key={content.code} scope="col" className={content.popular ? 'is-popular' : undefined}>
                {plan?.name ?? content.name}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => {
            const Icon = row.icon;
            return (
              <tr key={row.label}>
                <th scope="row">
                  <span className="so-pricing-compare__feature">
                    <Icon size={18} className="so-pricing-compare__icon" /> {row.label}
                  </span>
                </th>
                {columns.map(({ content, plan }, i) => (
                  <td key={content.code} className={content.popular ? 'is-popular' : undefined}>
                    <Cell value={cellValue(row, plan, i)} />
                  </td>
                ))}
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}

export const PlanComparisonTable = memo(PlanComparisonTableImpl);
