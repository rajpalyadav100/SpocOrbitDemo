import { FileText } from '../../components/icons';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { PolicyHero } from './PolicyHero';
import { OnThisPageNav } from './OnThisPageNav';
import { LegalQueriesCard } from './LegalQueriesCard';
import { PolicySection } from './PolicySection';
import { TermsHeroIllustration } from './TermsHeroIllustration';
import { useSectionNav } from './useSectionNav';
import {
  TERMS_CONTACT, TERMS_CTA, TERMS_HERO, TERMS_LAST_UPDATED_ISO, TERMS_LAST_UPDATED_LABEL, TERMS_QUERIES, TERMS_SECTIONS,
  TERMS_SECTION_IDS, TERMS_SUPPORT_EMAIL, TERMS_SUPPORT_EMAIL_HREF,
} from './termsContent';

/**
 * FE-LEGAL-002: public Terms & Conditions page (/terms), in the approved reference's order: hero; On This Page nav and
 * "Questions About These Terms?" card beside the 13 numbered terms sections; final CTA. Rendered inside PublicLayout
 * (shared header and footer, whose Legal › Terms & Conditions link is highlighted here); static, no data fetching.
 * All copy lives in termsContent.ts; layout and behaviour are shared with the Privacy Policy page (FE-LEGAL-001).
 */
export function TermsPage() {
  const { activeId, goTo } = useSectionNav(TERMS_SECTION_IDS);

  return (
    <div className="so-home so-mkt so-policy so-terms">
      <PolicyHero
        hero={TERMS_HERO}
        lastUpdatedIso={TERMS_LAST_UPDATED_ISO}
        lastUpdatedLabel={TERMS_LAST_UPDATED_LABEL}
        illustration={<TermsHeroIllustration />}
      />
      <div className="so-public-container so-policy__layout">
        <aside className="so-policy__aside">
          <OnThisPageNav items={TERMS_SECTIONS} activeId={activeId} onSelect={goTo} />
          <LegalQueriesCard content={TERMS_QUERIES} email={TERMS_SUPPORT_EMAIL} emailHref={TERMS_SUPPORT_EMAIL_HREF} />
        </aside>
        <article className="so-policy__content" aria-label="Terms & Conditions">
          {TERMS_SECTIONS.map((s, i) => (
            <PolicySection key={s.id} number={i + 1} section={s} contactItems={TERMS_CONTACT} contactLabel="Legal contact details" />
          ))}
        </article>
      </div>
      <FeatureFinalCta content={TERMS_CTA} icon={<FileText size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}
