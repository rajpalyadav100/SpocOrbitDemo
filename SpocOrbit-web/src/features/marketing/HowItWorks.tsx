import { Fragment } from 'react';
import { ArrowRight } from '../../components/icons';
import type { HowItWorksContent } from './marketingTypes';

/** FE-MKT-001 §5 / FE-MKT-002 §5: three numbered steps joined by arrows (reuses the homepage step styling). */
export function HowItWorks({ content }: { content: HowItWorksContent }) {
  return (
    <section className="so-home-section so-mkt-how" aria-labelledby="so-mkt-how-title">
      <div className="so-public-container">
        <h2 id="so-mkt-how-title" className="so-home-heading">{content.title}</h2>
        {content.description && <p className="so-home-subheading">{content.description}</p>}
        <ol className="so-mkt-how__list">
          {content.steps.map(({ title, description, icon: Icon }, i) => (
            <Fragment key={title}>
              {i > 0 && (
                <li className="so-mkt-how__arrow" aria-hidden="true">
                  <ArrowRight size={24} />
                </li>
              )}
              <li className="so-home-step so-mkt-how__step">
                <span className="so-home-step__badge" aria-hidden="true">{i + 1}</span>
                <span className="so-home-step__icon" aria-hidden="true"><Icon size={30} /></span>
                <h3 className="so-home-step__title">
                  <span className="visually-hidden">Step {i + 1}: </span>{title}
                </h3>
                <p className="so-home-step__description">{description}</p>
              </li>
            </Fragment>
          ))}
        </ol>
      </div>
    </section>
  );
}
