import { Rocket } from '../../components/icons';
import { ToastRegion } from '../../components/Toast';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { ForgotHelpPanel } from './ForgotHelpPanel';
import { ResetPasswordHero } from './ResetPasswordHero';
import { ResetRequirements } from './ResetRequirements';
import { RESET_CTA, RESET_HELP } from './resetPasswordContent';

/**
 * FE-AUTH-RP-001: public Set a New Password page (/reset-password?token=…), rendered inside PublicLayout (shared header
 * and footer) in the approved reference's section order. The card keeps the UTH-001 token check, API call and error mapping.
 */
export function ResetPasswordPage() {
  return (
    <div className="so-home so-mkt so-forgot so-reset">
      <ResetPasswordHero />
      <ResetRequirements />
      <ForgotHelpPanel content={RESET_HELP} id="so-reset-help-title" />
      <FeatureFinalCta content={RESET_CTA} icon={<Rocket size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
      {/* PublicLayout has no toast region; toasts from the card render here (ForgotPasswordPage precedent). */}
      <ToastRegion />
    </div>
  );
}
