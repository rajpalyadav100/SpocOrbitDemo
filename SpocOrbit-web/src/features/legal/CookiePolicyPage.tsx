import { Cookie } from '../../components/icons';
import { openCookiePreferences } from '../../consent/cookieConsent';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { CookieHeroIllustration } from './CookieHeroIllustration';
import { OnThisPageNav } from './OnThisPageNav';
import { PolicyHero } from './PolicyHero';
import { PolicySection } from './PolicySection';
import { ThirdPartyProviderCards } from './ThirdPartyProviderCards';
import { YourChoicesCard } from './YourChoicesCard';
import { useSectionNav } from './useSectionNav';
import {
  COOKIE_CHOICES, COOKIE_CONTACT, COOKIE_CTA, COOKIE_HERO, COOKIE_LAST_UPDATED_ISO, COOKIE_LAST_UPDATED_LABEL,
  COOKIE_PROVIDERS, COOKIE_SECTIONS, COOKIE_SECTION_IDS, THIRD_PARTY_SECTION_ID,
} from './cookieContent';

/**
 * FE-LEGAL-003: public Cookie Policy page (/cookie-policy), in the approved reference's order: hero; On This Page nav and
 * "Your Choices" card beside the 9 numbered sections; final CTA. Rendered inside PublicLayout (shared header and footer,
 * whose Legal › Cookie Policy link is highlighted here). Both "Manage Cookies" buttons open the one preference center
 * (consent/CookiePreferenceCenter, mounted in App.tsx). All copy lives in cookieContent.ts.
 */
export function CookiePolicyPage() {
  const { activeId, goTo } = useSectionNav(COOKIE_SECTION_IDS);

  return (
    <div className="so-home so-mkt so-policy so-cookie">
      <PolicyHero
        hero={COOKIE_HERO}
        lastUpdatedIso={COOKIE_LAST_UPDATED_ISO}
        lastUpdatedLabel={COOKIE_LAST_UPDATED_LABEL}
        illustration={<CookieHeroIllustration />}
      />
      <div className="so-public-container so-policy__layout">
        <aside className="so-policy__aside">
          <OnThisPageNav items={COOKIE_SECTIONS} activeId={activeId} onSelect={goTo} />
          <YourChoicesCard content={COOKIE_CHOICES} />
        </aside>
        <article className="so-policy__content" aria-label="Cookie Policy">
          {COOKIE_SECTIONS.map((s, i) => (
            <PolicySection key={s.id} number={i + 1} section={s} contactItems={COOKIE_CONTACT} contactLabel="Privacy contact details">
              {s.id === THIRD_PARTY_SECTION_ID ? <ThirdPartyProviderCards providers={COOKIE_PROVIDERS} /> : null}
            </PolicySection>
          ))}
        </article>
      </div>
      <FeatureFinalCta
        content={COOKIE_CTA}
        icon={<Cookie size={52} strokeWidth={1.6} />}
        art={<CtaGrowthArt />}
        onAction={openCookiePreferences}
      />
    </div>
  );
}
