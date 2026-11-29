import { HOW_INTEGRATIONS_WORK, HOW_IT_WORKS_ID } from './integrationsContent';
import { IntegrationsOrbitArt } from './IntegrationsOrbitArt';

/**
 * FE-INT-001 §5: "How Integrations Work?" — orbit illustration on the left, four numbered steps on the right.
 * Explanatory content only (not an interactive setup wizard).
 */
export function IntegrationSteps() {
  const { titleLead, titleAccent, titleTail, steps } = HOW_INTEGRATIONS_WORK;
  return (
    <section id={HOW_IT_WORKS_ID} className="so-home-section so-int-how" aria-labelledby="so-int-how-title" tabIndex={-1}>
      <div className="so-public-container so-int-how__inner">
        <IntegrationsOrbitArt />
        <div className="so-int-how__copy">
          <h2 id="so-int-how-title" className="so-home-heading so-int-heading">
            {titleLead} <span className="so-home-accent">{titleAccent}</span> {titleTail}
          </h2>
          <ol className="so-int-steps">
            {steps.map(({ title, description, icon: Icon }, i) => (
              <li key={title} className="so-int-step">
                <span className="so-int-step__num" aria-hidden="true">{i + 1}</span>
                <span className="so-int-step__icon" aria-hidden="true"><Icon size={28} /></span>
                <div className="so-int-step__text">
                  <h3 className="so-int-step__title"><span className="visually-hidden">Step {i + 1}: </span>{title}</h3>
                  <p className="so-int-step__description">{description}</p>
                </div>
              </li>
            ))}
          </ol>
        </div>
      </div>
    </section>
  );
}
