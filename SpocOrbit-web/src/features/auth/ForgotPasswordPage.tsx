import { Rocket } from '../../components/icons';
import { ToastRegion } from '../../components/Toast';
import { HowItWorks } from '../marketing/HowItWorks';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { ForgotPasswordHero } from './ForgotPasswordHero';
import { ForgotHelpPanel } from './ForgotHelpPanel';
import { FORGOT_CTA, FORGOT_HOW_IT_WORKS } from './forgotPasswordContent';

/**
 * FE-AUTH-FP-001: public Forgot Password page (/forgot-password), rendered inside PublicLayout (shared header and
 * footer) in the approved reference's section order. The form keeps the UTH-001 API call and error mapping.
 */
export function ForgotPasswordPage() {
  return (
    <div className="so-home so-mkt so-forgot">
      <ForgotPasswordHero />
      <div className="so-forgot__how">
        <HowItWorks content={FORGOT_HOW_IT_WORKS} />
      </div>
      <ForgotHelpPanel />
      <FeatureFinalCta content={FORGOT_CTA} icon={<Rocket size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
      {/* PublicLayout has no toast region; error toasts from the card render here (ContactPage precedent). */}
      <ToastRegion />
    </div>
  );
}
