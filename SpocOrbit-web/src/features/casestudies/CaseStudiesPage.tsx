import { Target } from '../../components/icons';
import { StatsStrip } from '../home/StatsStrip';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { CASE_CTA, CASE_STATS } from './caseStudyContent';
import { CaseStudiesHero } from './CaseStudiesHero';
import { FeaturedCaseStudy } from './FeaturedCaseStudy';
import { MoreSuccessStories } from './MoreSuccessStories';

/**
 * FE-CASE-001: public Case Studies page (/case-studies), rendered inside PublicLayout (shared header and footer), in the
 * approved reference's section order. Static content only (no case-study API yet; see caseStudyLib.ts).
 */
export function CaseStudiesPage() {
  return (
    <div className="so-home so-mkt so-case">
      <CaseStudiesHero />
      <StatsStrip items={CASE_STATS} label="Success statistics" className="so-about-stats so-case-stats" />
      <FeaturedCaseStudy />
      <MoreSuccessStories />
      <FeatureFinalCta content={CASE_CTA} icon={<Target size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}
