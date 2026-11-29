import { Fragment } from 'react';
import { ArrowRight } from '../../components/icons';
import { STEPS } from './homeContent';

/** FE-HOME-001 §5: three-step workflow (numbered icons joined by arrows). */
export function StepsSection() {
  return (
    <section className="so-home-section so-home-section--tight" aria-labelledby="so-home-steps-title">
      <div className="so-public-container">
        <div className="so-home-steps">
          <div className="so-home-steps__intro">
            <h2 id="so-home-steps-title" className="so-home-steps__title">
              {STEPS.titleLead}
              <br />
              {STEPS.titleIn} <span className="so-home-accent">{STEPS.titleAccent}</span>
            </h2>
            <p className="so-home-steps__description">{STEPS.description}</p>
          </div>
          <ol className="so-home-steps__list">
            {STEPS.items.map(({ title, description, icon: Icon }, i) => (
              <Fragment key={title}>
                {i > 0 && (
                  <li className="so-home-steps__arrow" aria-hidden="true">
                    <ArrowRight size={22} />
                  </li>
                )}
                <li className="so-home-step">
                  <span className="so-home-step__badge" aria-hidden="true">{i + 1}</span>
                  <span className="so-home-step__icon" aria-hidden="true"><Icon size={28} /></span>
                  <h3 className="so-home-step__title">
                    <span className="visually-hidden">Step {i + 1}: </span>{title}
                  </h3>
                  <p className="so-home-step__description">{description}</p>
                </li>
              </Fragment>
            ))}
          </ol>
        </div>
      </div>
    </section>
  );
}
