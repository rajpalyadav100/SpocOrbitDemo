import { MarketingPreviewFrame } from './MarketingPreviewFrame';
import { PreviewLineChart } from './PreviewLineChart';
import { PreviewStatTile } from './PreviewStatTile';
import { Plant } from './PlatformDashboardPreview';
import { REPORTING_PREVIEW } from './seoReportingContent';

/** Decorative PDF file (folded corner, red PDF tag, download arrow) overlapping the laptop's bottom-right corner. */
function PdfFile({ label }: { label: string }) {
  return (
    <svg className="so-mkt-report-art__pdf" viewBox="0 0 80 100" width="80" height="100" aria-hidden="true">
      <path d="M8 2h46l24 24v66a6 6 0 0 1-6 6H8a6 6 0 0 1-6-6V8a6 6 0 0 1 6-6z" className="so-mkt-report-art__pdf-page" />
      <path d="M54 2v18a6 6 0 0 0 6 6h18" className="so-mkt-report-art__pdf-fold" />
      <rect x="10" y="38" width="46" height="20" rx="3" className="so-mkt-report-art__pdf-tag" />
      <text x="33" y="52.5" textAnchor="middle" className="so-mkt-report-art__pdf-text">{label}</text>
      <path d="M40 66v16M33 76l7 7 7-7M30 88h20" className="so-mkt-report-art__pdf-arrow" />
    </svg>
  );
}

/**
 * FE-MKT-005 §2: hero illustration — plant, laptop showing the SpocOrbit "SEO Report" (sidebar, three growth tiles,
 * organic growth chart) and a PDF download file. Sample figures only; never interactive.
 */
export function SeoReportPreview() {
  const p = REPORTING_PREVIEW;
  return (
    <div className="so-mkt-platform-art so-mkt-report-art">
      <Plant />
      <div className="so-pricing-laptop so-mkt-platform-art__laptop">
        <div className="so-pricing-laptop__screen">
          <MarketingPreviewFrame
            label="Illustrative SpocOrbit SEO Report with sample figures: organic traffic +320%, keyword rankings +185% and conversions +4.8x"
            menu={p.menu}
            activeIndex={p.activeMenuIndex}
            title={p.title}
          >
            <div className="so-mkt-preview__stats so-mkt-report-art__stats">
              {p.stats.map((s) => <PreviewStatTile key={s.label} {...s} />)}
            </div>
            <div className="so-mkt-preview__card so-mkt-report-art__chart">
              <PreviewLineChart id="so-mkt-report-hero-fill" series={p.series} xLabels={p.months} yAxis={p.yAxis} />
            </div>
          </MarketingPreviewFrame>
        </div>
        <div className="so-pricing-laptop__base" aria-hidden="true" />
      </div>
      <PdfFile label={p.download} />
    </div>
  );
}
