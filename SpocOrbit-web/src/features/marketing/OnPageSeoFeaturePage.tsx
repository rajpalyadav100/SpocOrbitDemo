import { Target } from '../../components/icons';
import { FeatureHero } from './FeatureHero';
import { FeatureGrid } from './FeatureGrid';
import { WhySection } from './WhySection';
import { HowItWorks } from './HowItWorks';
import { FeatureFinalCta } from './FeatureFinalCta';
import { OnPageAuditPreview } from './OnPageAuditPreview';
import { WhyIllustration } from './WhyIllustration';
import { ANALYSIS, BREADCRUMB, HOW_IT_WORKS, ONPAGE_CTA, ONPAGE_HERO, WHY } from './onPageSeoContent';

/**
 * FE-MKT-001: public On-Page SEO feature page (/features/on-page-seo), in the approved reference's section order.
 * Rendered inside PublicLayout (shared header and footer); static, no data fetching.
 * FE-MKT-002: sections are shared with the Off-Page page and receive their content as props.
 */
export function OnPageSeoFeaturePage() {
  return (
    <div className="so-home so-mkt">
      <FeatureHero breadcrumb={BREADCRUMB} content={ONPAGE_HERO} preview={<OnPageAuditPreview />} />
      <FeatureGrid content={ANALYSIS} />
      <WhySection content={WHY} illustration={<WhyIllustration />} />
      <HowItWorks content={HOW_IT_WORKS} />
      <FeatureFinalCta content={ONPAGE_CTA} icon={<Target size={52} strokeWidth={1.6} />} />
    </div>
  );
}
