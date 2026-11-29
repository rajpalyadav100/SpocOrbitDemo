import { MarketingFeatureCard } from './MarketingFeatureCard';
import { SampleSeoReport } from './SampleSeoReport';
import { REPORT_TYPES, SAMPLE_REPORT } from './seoReportingContent';

/**
 * FE-MKT-005 §4: "Comprehensive SEO Reporting" — six static report cards (3×2) on the left, the Sample SEO Report
 * preview on the right. Cards are display-only (no links).
 */
export function ReportingOverview() {
  const c = REPORT_TYPES;
  return (
    <section className="so-home-section so-mkt-overview" aria-labelledby="so-mkt-overview-title">
      <div className="so-public-container so-mkt-overview__inner">
        <div className="so-mkt-overview__types">
          <h2 id="so-mkt-overview-title" className="so-mkt-overview__title">
            {c.titleLead} <span className="so-home-accent">{c.titleAccent}</span>
          </h2>
          <p className="so-mkt-overview__subtitle">{c.subtitle}</p>
          <ul className="so-mkt-overview__grid">
            {c.cards.map((card) => (
              <li key={card.title}>
                <MarketingFeatureCard {...card} />
              </li>
            ))}
          </ul>
        </div>
        <div className="so-mkt-overview__sample">
          <h3 className="so-mkt-overview__sample-title">{SAMPLE_REPORT.heading}</h3>
          <SampleSeoReport />
        </div>
      </div>
    </section>
  );
}
