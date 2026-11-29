import { Rocket } from '../../components/icons';
import { ToastRegion } from '../../components/Toast';
import { HowItWorks } from '../marketing/HowItWorks';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { ForgotHelpPanel } from './ForgotHelpPanel';
import { VerifyEmailHero } from './VerifyEmailHero';
import { VERIFY_CTA, VERIFY_HELP, VERIFY_NEXT_STEPS } from './verifyEmailContent';

/**
 * AUTH-002: public Verify Your Email page (/verify-email, and /verify-email?token=… from the emailed link), rendered
 * inside PublicLayout (shared header and footer) in the approved reference's section order. The card keeps the
 * AUTH-002 verify/resend API calls, token handling and error mapping.
 */
export function VerifyEmailPage() {
  return (
    <div className="so-home so-mkt so-forgot so-verify">
      <VerifyEmailHero />
      <div className="so-forgot__how">
        <HowItWorks content={VERIFY_NEXT_STEPS} />
      </div>
      <ForgotHelpPanel content={VERIFY_HELP} id="so-verify-help-title" />
      <FeatureFinalCta content={VERIFY_CTA} icon={<Rocket size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
      {/* PublicLayout has no toast region; toasts from the card render here (ForgotPasswordPage precedent). */}
      <ToastRegion />
    </div>
  );
}
