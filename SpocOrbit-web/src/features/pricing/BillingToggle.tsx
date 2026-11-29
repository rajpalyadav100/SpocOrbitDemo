import { useRef, type KeyboardEvent } from 'react';
import { BILLING_TOGGLE as T } from './pricingContent';
import type { BillingInterval } from './pricingLib';

const OPTIONS: { value: BillingInterval; label: string }[] = [
  { value: 'month', label: T.monthly },
  { value: 'year', label: T.yearly },
];

/**
 * FE-PRICE-001 §3: Monthly / Yearly pill switch (radio group: click, or Arrow keys to move and select).
 * The "Save 20%" badge only shows once yearly prices are configured; until then Yearly explains that billing is monthly.
 */
export function BillingToggle({ value, onChange }: { value: BillingInterval; onChange: (v: BillingInterval) => void }) {
  const refs = useRef<(HTMLButtonElement | null)[]>([]);

  const onKeyDown = (e: KeyboardEvent<HTMLButtonElement>, index: number) => {
    if (!['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'].includes(e.key)) return;
    e.preventDefault();
    const next = (index + 1) % OPTIONS.length; // two options: any arrow moves to the other one
    onChange(OPTIONS[next].value);
    refs.current[next]?.focus();
  };

  return (
    <div className="so-pricing-toggle">
      <span className="so-pricing-toggle__spark so-pricing-toggle__spark--left" aria-hidden="true"><i /><i /><i /></span>
      <div className="so-pricing-toggle__group" role="radiogroup" aria-label={T.label}>
        {OPTIONS.map((o, i) => {
          const checked = value === o.value;
          return (
            <button
              key={o.value}
              ref={(el) => { refs.current[i] = el; }}
              type="button"
              role="radio"
              aria-checked={checked}
              tabIndex={checked ? 0 : -1}
              className={`so-pricing-toggle__option${checked ? ' is-active' : ''}`}
              onClick={() => onChange(o.value)}
              onKeyDown={(e) => onKeyDown(e, i)}
            >
              {o.label}
            </button>
          );
        })}
        {T.yearlyAvailable && <span className="so-pricing-toggle__badge">{T.saveBadge}</span>}
      </div>
      <span className="so-pricing-toggle__spark so-pricing-toggle__spark--right" aria-hidden="true"><i /><i /><i /></span>
      <p className="so-pricing-toggle__note" role="status">
        {value === 'year' && !T.yearlyAvailable ? T.yearlyUnavailable : ''}
      </p>
    </div>
  );
}
