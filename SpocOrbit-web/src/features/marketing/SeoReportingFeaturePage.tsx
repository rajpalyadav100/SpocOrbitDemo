import { Target } from '../../components/icons';
import { StatsStrip } from '../home/StatsStrip';
import { FeatureHero } from './FeatureHero';
import { ReportingOverview } from './ReportingOverview';
import { TemplatesAndAutomation } from './TemplatesAndAutomation';
import { WhySection } from './WhySection';
import { FeatureFinalCta } from './FeatureFinalCta';
import { CtaGrowthArt } from './CtaGrowthArt';
import { SeoReportPreview } from './SeoReportPreview';
import { ReportDeliveryIllustration } from './ReportDeliveryIllustration';
import { REPORTING_BENEFITS, REPORTING_CTA, REPORTING_HERO, REPORTING_WHY } from './seoReportingContent';

/**
 * FE-MKT-005: public SEO Reporting feature page (/features/seo-reporting), in the approved reference's section order.
 * Rendered inside PublicLayout (shared header and footer); static, no data fetching, no report generation.
 */
export function SeoReportingFeaturePage() {
  return (
    <div className="so-home so-mkt so-mkt--reporting">
      <FeatureHero content={REPORTING_HERO} preview={<SeoReportPreview />} />
      <StatsStrip items={REPORTING_BENEFITS} label="Reporting benefits" className="so-mkt-benefits" />
      <ReportingOverview />
      <TemplatesAndAutomation />
      <WhySection content={REPORTING_WHY} illustration={<ReportDeliveryIllustration />} inlineAccent />
      <FeatureFinalCta content={REPORTING_CTA} icon={<Target size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}
