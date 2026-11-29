import { useEffect } from 'react';
import { useLocation } from 'react-router-dom';
import { HomeHero } from './HomeHero';
import { TrustedBy } from './TrustedBy';
import { FeatureGrid } from './FeatureGrid';
import { StepsSection } from './StepsSection';
import { StatsStrip } from './StatsStrip';
import { PricingSection } from './PricingSection';
import { Testimonials } from './Testimonials';
import { FinalCta } from './FinalCta';

/** FE-HOME-001: public SpocOrbit homepage, in the approved reference's section order. Rendered inside PublicLayout. */
export function HomePage() {
  const { hash } = useLocation();

  // In-page anchors (/#features, /#pricing): the router changes the hash but does not scroll.
  useEffect(() => {
    if (!hash) return;
    const target = document.getElementById(hash.slice(1));
    target?.scrollIntoView?.({ behavior: 'smooth', block: 'start' });
  }, [hash]);

  return (
    <div className="so-home">
      <HomeHero />
      <TrustedBy />
      <FeatureGrid />
      <StepsSection />
      <StatsStrip />
      <PricingSection />
      <Testimonials />
      <FinalCta />
    </div>
  );
}
