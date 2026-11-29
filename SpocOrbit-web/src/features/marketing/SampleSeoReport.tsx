import { PreviewLineChart } from './PreviewLineChart';
import { PreviewStatTile } from './PreviewStatTile';
import { SAMPLE_REPORT } from './seoReportingContent';

/**
 * FE-MKT-005 §4: "Sample SEO Report" preview card — branding, period, four metric tiles and the May–October organic
 * traffic trend. Illustrative sample data only: the figure is labelled as such and its markup is hidden from AT.
 */
export function SampleSeoReport() {
  const r = SAMPLE_REPORT;
  return (
    <figure
      className="so-mkt-sample"
      aria-label={`Illustrative sample ${r.frequency.toLowerCase()} (${r.period}): SEO score 92 out of 100, 1.2M organic traffic, 3.4K keywords, +320% growth, organic traffic rising from May to October`}
    >
      <div className="so-mkt-sample__card" aria-hidden="true">
        <div className="so-mkt-sample__head">
          <div>
            <img className="so-mkt-sample__logo" src="/brand/spocorbit-logo.png" alt="" width={96} height={21} loading="lazy" />
            <p className="so-mkt-sample__title">{r.title}</p>
          </div>
          <div className="so-mkt-sample__meta">
            <p className="so-mkt-sample__frequency">{r.frequency}</p>
            <p className="so-mkt-sample__period">{r.period}</p>
          </div>
        </div>
        <div className="so-mkt-preview__stats so-mkt-sample__stats">
          {r.stats.map((s) => <PreviewStatTile key={s.label} {...s} />)}
        </div>
        <div className="so-mkt-preview__card so-mkt-sample__chart">
          <p className="so-mkt-sample__chart-title">{r.chartTitle}</p>
          <PreviewLineChart id="so-mkt-sample-fill" series={r.series} xLabels={r.months} yAxis={r.yAxis} />
        </div>
      </div>
    </figure>
  );
}
