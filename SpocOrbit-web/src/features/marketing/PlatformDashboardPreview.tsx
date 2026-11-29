import { MarketingPreviewFrame } from './MarketingPreviewFrame';
import { PreviewLineChart } from './PreviewLineChart';
import { PreviewStatTile } from './PreviewStatTile';
import { PLATFORM_PREVIEW } from './platformFeaturesContent';

/**
 * Decorative potted plant beside the laptop (reference hero, left of the screen).
 * FE-MKT-005: exported (with an optional class) for the SEO Reporting illustrations.
 */
export function Plant({ className = 'so-mkt-platform-art__plant' }: { className?: string }) {
  return (
    <svg className={className} viewBox="0 0 120 200" width="120" height="200" aria-hidden="true">
      <path d="M60 128C56 92 40 66 18 52c8 30 20 56 42 76z" fill="#3f7d4e" />
      <path d="M60 128C64 86 82 54 108 40c-6 34-22 64-48 88z" fill="#4f9a5f" />
      <path d="M60 130C50 104 52 64 66 26c10 36 8 72-6 104z" fill="#2f6b3d" />
      <path d="M60 130c0-30-2-58-6-86" stroke="#24552f" strokeWidth="2" fill="none" />
      <path d="M34 128h52l-6 64a6 6 0 0 1-6 6H46a6 6 0 0 1-6-6z" fill="#ffffff" />
      <path d="M34 128h52l-1 10H35z" fill="#ece3fd" />
    </svg>
  );
}

/**
 * FE-MKT-004 §2: hero illustration — laptop showing the SpocOrbit "SEO Dashboard" (sidebar, four stat tiles,
 * organic growth chart) with a plant on the left. Sample figures only; never interactive.
 */
export function PlatformDashboardPreview() {
  const p = PLATFORM_PREVIEW;
  return (
    <div className="so-mkt-platform-art">
      <Plant />
      <div className="so-pricing-laptop so-mkt-platform-art__laptop">
        <div className="so-pricing-laptop__screen">
          <MarketingPreviewFrame
            label="Illustrative SpocOrbit SEO dashboard with sample metrics: SEO score 92 out of 100, 1.2M organic traffic, 3.4K keywords and +320% growth"
            menu={p.menu}
            activeIndex={p.activeMenuIndex}
            title={p.title}
          >
            <div className="so-mkt-preview__stats so-mkt-platform-art__stats">
              {p.stats.map((s) => <PreviewStatTile key={s.label} {...s} />)}
            </div>
            <div className="so-mkt-preview__card so-mkt-platform-art__chart">
              <PreviewLineChart id="so-mkt-platform-hero-fill" series={p.series} />
            </div>
          </MarketingPreviewFrame>
        </div>
        <div className="so-pricing-laptop__base" aria-hidden="true" />
      </div>
    </div>
  );
}
