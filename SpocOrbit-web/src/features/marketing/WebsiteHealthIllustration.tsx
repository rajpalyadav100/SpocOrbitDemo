import { MarketingPreviewFrame } from './MarketingPreviewFrame';
import { PreviewLineChart } from './PreviewLineChart';
import { PreviewStatTile } from './PreviewStatTile';
import { ScoreRing } from './ScoreRing';
import { WEBSITE_HEALTH } from './platformFeaturesContent';

/**
 * FE-MKT-004 §4: "Why Choose SpocOrbit?" illustration — purple laptop showing "Website Health" (sidebar, 92/100
 * score ring, organic traffic chart, Critical / High / Medium / Low tiles). Sample figures only.
 */
export function WebsiteHealthIllustration() {
  const h = WEBSITE_HEALTH;
  return (
    <div className="so-pricing-laptop so-mkt-platform-health">
      <div className="so-pricing-laptop__screen">
        <MarketingPreviewFrame
          label="Illustrative SpocOrbit Website Health dashboard: SEO score 92 out of 100 with 0 critical, 12 high, 28 medium and 6 low issues"
          menu={h.menu}
          activeIndex={h.activeMenuIndex}
          title={h.title}
        >
          <div className="so-mkt-platform-health__top">
            <div className="so-mkt-preview__card so-mkt-preview__score">
              <ScoreRing score={h.score} size={104} label={h.scoreLabel} />
            </div>
            <div className="so-mkt-preview__card so-mkt-platform-health__chart">
              <PreviewLineChart id="so-mkt-platform-health-fill" series={h.series} />
            </div>
          </div>
          <div className="so-mkt-preview__stats so-mkt-platform-health__severity">
            {h.severities.map((s) => <PreviewStatTile key={s.label} {...s} />)}
          </div>
        </MarketingPreviewFrame>
      </div>
      <div className="so-pricing-laptop__base" aria-hidden="true" />
    </div>
  );
}
