import { Fragment } from 'react';
import { ArrowRight } from '../../components/icons';
import { ReportTemplateCard } from './ReportTemplateCard';
import { AUTOMATE_SHARE, REPORT_TEMPLATES } from './seoReportingContent';

/**
 * FE-MKT-005 §5–6: "Report Templates" (three display-only thumbnails) and "Automate & Share" (three numbered steps
 * joined by arrows) side by side, as in the reference. Explanatory only: no configuration controls.
 */
export function TemplatesAndAutomation() {
  const t = REPORT_TEMPLATES;
  const a = AUTOMATE_SHARE;
  return (
    <div className="so-home-section so-mkt-split">
      <div className="so-public-container so-mkt-split__inner">
        <section className="so-mkt-split__col" aria-labelledby="so-mkt-templates-title">
          <h2 id="so-mkt-templates-title" className="so-mkt-split__title">
            {t.titleLead} <span className="so-home-accent">{t.titleAccent}</span>
          </h2>
          <p className="so-mkt-split__subtitle">{t.subtitle}</p>
          <ul className="so-mkt-split__templates">
            {t.items.map((item) => (
              <li key={item.name}>
                <ReportTemplateCard {...item} />
              </li>
            ))}
          </ul>
        </section>

        <section className="so-mkt-split__col so-mkt-split__col--automate" aria-labelledby="so-mkt-automate-title">
          <h2 id="so-mkt-automate-title" className="so-mkt-split__title">
            {a.titleLead} <span className="so-home-accent">{a.titleAccent}</span>
          </h2>
          <p className="so-mkt-split__subtitle">{a.description}</p>
          <ol className="so-mkt-flow">
            {a.steps.map(({ title, description, icon: Icon }, i) => (
              <Fragment key={title}>
                {i > 0 && (
                  <li className="so-mkt-flow__arrow" aria-hidden="true">
                    <ArrowRight size={20} />
                  </li>
                )}
                <li className="so-mkt-flow__step">
                  <span className="so-mkt-flow__icon" aria-hidden="true"><Icon size={34} strokeWidth={1.75} /></span>
                  <h3 className="so-mkt-flow__title">
                    <span className="visually-hidden">Step </span>{i + 1}. {title}
                  </h3>
                  <p className="so-mkt-flow__description">{description}</p>
                </li>
              </Fragment>
            ))}
          </ol>
        </section>
      </div>
    </div>
  );
}
