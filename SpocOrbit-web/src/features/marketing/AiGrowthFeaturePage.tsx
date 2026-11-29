import { Sparkles } from '../../components/icons';
import { FeatureHero } from './FeatureHero';
import { FeatureGrid } from './FeatureGrid';
import { WhySection } from './WhySection';
import { HowItWorks } from './HowItWorks';
import { AudienceGrid } from './AudienceGrid';
import { FeatureFinalCta } from './FeatureFinalCta';
import { CtaGrowthArt } from './CtaGrowthArt';
import { AiGrowthPreview } from './AiGrowthPreview';
import { AiGrowthIllustration } from './AiGrowthIllustration';
import {
  AI_BREADCRUMB, AI_CAPABILITIES, AI_CTA, AI_HERO, AI_HOW_IT_WORKS, AI_USE_CASES, AI_WHY,
} from './aiGrowthContent';

/**
 * FE-MKT-003: public AI Growth Manager feature page (/features/ai-growth-manager), in the approved reference's
 * section order. Rendered inside PublicLayout (shared header and footer); static, no data fetching, no AI calls.
 */
export function AiGrowthFeaturePage() {
  return (
    <div className="so-home so-mkt so-mkt--ai">
      <FeatureHero breadcrumb={AI_BREADCRUMB} content={AI_HERO} preview={<AiGrowthPreview />} />
      <FeatureGrid content={AI_CAPABILITIES} plainIcons />
      <WhySection content={AI_WHY} illustration={<AiGrowthIllustration />} inlineAccent />
      <HowItWorks content={AI_HOW_IT_WORKS} />
      <AudienceGrid title={AI_USE_CASES.title} audiences={AI_USE_CASES.audiences} />
      <FeatureFinalCta content={AI_CTA} icon={<Sparkles size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}
