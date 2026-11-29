import type { ReactNode } from 'react';
import { Check } from '../../components/icons';
import type { WhyContent } from './marketingTypes';

/**
 * FE-MKT-001 §4 / FE-MKT-002 §4: "Why …?" section, illustration left and benefits right.
 * `inlineAccent` keeps the accent words on the heading's line (Off-Page reference) instead of their own line.
 */
export function WhySection({ content: w, illustration, inlineAccent = false }: { content: WhyContent; illustration: ReactNode; inlineAccent?: boolean }) {
  return (
    <section className={`so-home-section so-mkt-why${inlineAccent ? ' so-mkt-why--inline' : ''}`} aria-labelledby="so-mkt-why-title">
      <div className="so-public-container so-mkt-why__inner">
        <div className="so-mkt-why__visual">{illustration}</div>
        <div className="so-mkt-why__copy">
          <h2 id="so-mkt-why-title" className="so-mkt-why__title">
            {w.titleLead} <span className={`${inlineAccent ? '' : 'so-mkt-why__accent '}so-home-accent`}>{w.titleAccent}</span>{w.titleTail}
          </h2>
          <ul className="so-mkt-why__list">
            {w.benefits.map((b) => (
              <li key={b}>
                <span className="so-mkt-why__tick" aria-hidden="true"><Check size={13} strokeWidth={3} /></span>
                {b}
              </li>
            ))}
          </ul>
        </div>
      </div>
    </section>
  );
}
