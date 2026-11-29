import { useId, useState } from 'react';
import { Minus, Plus } from '../../components/icons';
import type { FaqItem } from './pricingContent';

/**
 * FE-PRICE-001 §6: FAQ accordion. Each question is a button (Enter / Space via the native button) that expands or
 * collapses its own answer; items open independently and all start collapsed, as in the reference.
 */
export function FaqAccordion({ items }: { items: FaqItem[] }) {
  const baseId = useId();
  const [open, setOpen] = useState<ReadonlySet<number>>(() => new Set());

  const toggle = (i: number) =>
    setOpen((prev) => {
      const next = new Set(prev);
      if (next.has(i)) next.delete(i);
      else next.add(i);
      return next;
    });

  return (
    <ul className="so-pricing-faq__list">
      {items.map((item, i) => {
        const expanded = open.has(i);
        const buttonId = `${baseId}-q${i}`;
        const panelId = `${baseId}-a${i}`;
        return (
          <li key={item.question} className={`so-pricing-faq__item${expanded ? ' is-open' : ''}`}>
            <h3 className="so-pricing-faq__question">
              <button id={buttonId} type="button" className="so-pricing-faq__toggle" aria-expanded={expanded} aria-controls={panelId} onClick={() => toggle(i)}>
                <span>{item.question}</span>
                {expanded ? <Minus size={18} className="so-pricing-faq__sign" /> : <Plus size={18} className="so-pricing-faq__sign" />}
              </button>
            </h3>
            <div id={panelId} role="region" aria-labelledby={buttonId} className="so-pricing-faq__answer" hidden={!expanded}>
              <p>{item.answer}</p>
            </div>
          </li>
        );
      })}
    </ul>
  );
}
