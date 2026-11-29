import { AboutImage } from '../about/AboutImage';
import { CASE_HERO as H } from './caseStudyContent';

/**
 * FE-CASE-001 §2: hero art (laptop with the SpocOrbit logo and SEO growth chart, plant, three floating metric chips on
 * the lavender background). Rendered from the approved artwork (temporary crop until the original export is supplied);
 * its edges are feathered into the hero background. Figures are illustrative.
 */
export function CaseStudiesHeroIllustration() {
  return (
    <div className="so-case-art">
      <AboutImage {...H.image} className="so-case-art__img" priority />
    </div>
  );
}
