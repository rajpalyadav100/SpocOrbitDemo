import { useMemo } from 'react';
import { RefundRupee } from '../../components/icons';
import { CONTACT_PATH } from '../../components/publicNav';
import { useSignedIn } from '../home/useSignedIn';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { LegalQueriesCard } from './LegalQueriesCard';
import { NumberedSteps } from './NumberedSteps';
import { OnThisPageNav } from './OnThisPageNav';
import { PolicyHero } from './PolicyHero';
import { PolicySection } from './PolicySection';
import { RefundHeroIllustration } from './RefundHeroIllustration';
import { useSectionNav } from './useSectionNav';
import {
  REFUND_CONTACT, REFUND_CTA, REFUND_HERO, REFUND_LAST_UPDATED_ISO, REFUND_LAST_UPDATED_LABEL, REFUND_PROCESS_SECTION_ID,
  REFUND_QUERIES, REFUND_SECTIONS, REFUND_SECTION_IDS, REFUND_STEPS, REFUND_SUPPORT_EMAIL, REFUND_SUPPORT_EMAIL_HREF,
  SUBSCRIPTION_CHANGES_SECTION_ID, subscriptionChangeLinks,
} from './refundContent';

/**
 * FE-LEGAL-004: public Refund Policy page (/refund-policy), in the approved reference's order: hero; On This Page nav
 * and Need Help? card beside the 8 numbered sections; final CTA (Contact Support → the existing Contact page). Rendered
 * inside PublicLayout (shared header and footer, whose Legal › Refund Policy link is highlighted here). Static: no data
 * fetching, no refund submission or billing logic. All copy lives in refundContent.ts.
 */
export function RefundPolicyPage() {
  const { activeId, goTo } = useSectionNav(REFUND_SECTION_IDS);
  const signedIn = useSignedIn();

  // §7: link plan changes / cancellation to the existing pricing and billing flows (target depends on the session).
  const sections = useMemo(
    () => REFUND_SECTIONS.map((s) => (s.id === SUBSCRIPTION_CHANGES_SECTION_ID ? { ...s, bulletLinks: subscriptionChangeLinks(signedIn) } : s)),
    [signedIn],
  );

  return (
    <div className="so-home so-mkt so-policy so-refund">
      <PolicyHero
        hero={REFUND_HERO}
        lastUpdatedIso={REFUND_LAST_UPDATED_ISO}
        lastUpdatedLabel={REFUND_LAST_UPDATED_LABEL}
        illustration={<RefundHeroIllustration />}
      />
      <div className="so-public-container so-policy__layout">
        <aside className="so-policy__aside">
          <OnThisPageNav items={REFUND_SECTIONS} activeId={activeId} onSelect={goTo} />
          <LegalQueriesCard content={REFUND_QUERIES} email={REFUND_SUPPORT_EMAIL} emailHref={REFUND_SUPPORT_EMAIL_HREF} />
        </aside>
        <article className="so-policy__content" aria-label="Refund Policy">
          {sections.map((s, i) => (
            <PolicySection key={s.id} number={i + 1} section={s} contactItems={REFUND_CONTACT} contactLabel="Refund contact details">
              {s.id === REFUND_PROCESS_SECTION_ID ? <NumberedSteps steps={REFUND_STEPS} ariaLabel="Refund request steps" /> : null}
            </PolicySection>
          ))}
        </article>
      </div>
      <FeatureFinalCta
        content={REFUND_CTA}
        icon={<RefundRupee size={52} strokeWidth={1.6} />}
        art={<CtaGrowthArt />}
        to={CONTACT_PATH}
      />
    </div>
  );
}
