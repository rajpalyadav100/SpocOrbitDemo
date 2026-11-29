import { Rocket } from '../../components/icons';
import { StatsStrip } from '../home/StatsStrip';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { ABOUT_CTA, ABOUT_STATS } from './aboutContent';
import { AboutHero } from './AboutHero';
import { MissionVision } from './MissionVision';
import { CoreValues } from './CoreValues';
import { TeamSection } from './TeamSection';
import { AboutTrusted } from './AboutTrusted';

/**
 * FE-ABOUT-001: public About SpocOrbit page (/about), rendered inside PublicLayout (shared header and footer),
 * in the approved reference's section order. Static content only; no API calls.
 */
export function AboutPage() {
  return (
    <div className="so-home so-mkt so-about">
      <AboutHero />
      <StatsStrip items={ABOUT_STATS} label="Company statistics" className="so-about-stats" />
      <MissionVision />
      <CoreValues />
      <TeamSection />
      <AboutTrusted />
      <FeatureFinalCta content={ABOUT_CTA} icon={<Rocket size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}
