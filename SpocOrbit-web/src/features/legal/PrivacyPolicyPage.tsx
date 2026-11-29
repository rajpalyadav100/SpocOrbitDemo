import { ShieldCheck } from '../../components/icons';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { PolicyHero } from './PolicyHero';
import { OnThisPageNav } from './OnThisPageNav';
import { LegalQueriesCard } from './LegalQueriesCard';
import { PolicySection } from './PolicySection';
import { PrivacyHeroIllustration } from './PrivacyHeroIllustration';
import { useSectionNav } from './useSectionNav';
import {
  PRIVACY_CONTACT, PRIVACY_CTA, PRIVACY_EMAIL, PRIVACY_EMAIL_HREF, PRIVACY_HERO, PRIVACY_LAST_UPDATED_ISO,
  PRIVACY_LAST_UPDATED_LABEL, PRIVACY_QUERIES, PRIVACY_SECTIONS, PRIVACY_SECTION_IDS,
} from './privacyContent';

/**
 * FE-LEGAL-001: public Privacy Policy page (/privacy-policy), in the approved reference's order: hero; On This Page nav
 * and Privacy Queries card beside the 11 numbered policy sections; final CTA. Rendered inside PublicLayout (shared
 * header and footer); static, no data fetching. All copy lives in privacyContent.ts.
 */
export function PrivacyPolicyPage() {
  const { activeId, goTo } = useSectionNav(PRIVACY_SECTION_IDS);

  return (
    <div className="so-home so-mkt so-policy">
      <PolicyHero
        hero={PRIVACY_HERO}
        lastUpdatedIso={PRIVACY_LAST_UPDATED_ISO}
        lastUpdatedLabel={PRIVACY_LAST_UPDATED_LABEL}
        illustration={<PrivacyHeroIllustration />}
      />
      <div className="so-public-container so-policy__layout">
        <aside className="so-policy__aside">
          <OnThisPageNav items={PRIVACY_SECTIONS} activeId={activeId} onSelect={goTo} />
          <LegalQueriesCard content={PRIVACY_QUERIES} email={PRIVACY_EMAIL} emailHref={PRIVACY_EMAIL_HREF} />
        </aside>
        <article className="so-policy__content" aria-label="Privacy Policy">
          {PRIVACY_SECTIONS.map((s, i) => (
            <PolicySection key={s.id} number={i + 1} section={s} contactItems={PRIVACY_CONTACT} contactLabel="Privacy contact details" />
          ))}
        </article>
      </div>
      <FeatureFinalCta content={PRIVACY_CTA} icon={<ShieldCheck size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}
