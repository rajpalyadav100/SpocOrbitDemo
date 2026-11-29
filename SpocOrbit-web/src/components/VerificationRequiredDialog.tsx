import { useNavigate } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../app/hooks';
import { logout } from '../features/auth/authSlice';
import { EnvelopeBadgeIllustration, ResendCooldownNote } from '../features/auth/AuthStatus';
import { useResendVerification } from '../features/auth/useResendVerification';
import { VERIFY_MESSAGES } from '../features/auth/verificationMessages';
import { Dialog } from './Dialog';
import { Button } from './Button';
import { Alert } from './Alert';
import { LogOut, RefreshCw } from './icons';

/** Escape must not dismiss the block. */
const stayOpen = () => {};

/**
 * AUTH-002 Screen 9: blocks the whole app for an unverified account (PO decision, 2026-11-21).
 * It cannot be closed. Verification, resend and sign-out stay available. AppShell removes it once the
 * refreshed account state reports the email as verified. Feedback is inline because the shell has no
 * toast region of its own.
 */
export function VerificationRequiredDialog() {
  const dispatch = useAppDispatch();
  const navigate = useNavigate();
  const email = useAppSelector((state) => state.auth.user?.email);
  const resend = useResendVerification();

  const signOut = () => {
    void dispatch(logout());
    navigate('/login', { replace: true });
  };

  return (
    <Dialog title="Verify your email to continue" onClose={stayOpen} className="so-email-verify-dialog">
      <div className="so-email-verify-dialog__icon">
        <EnvelopeBadgeIllustration badge={RefreshCw} tone="warning" />
      </div>
      <p>Your email address is not verified yet. Please verify your email to access this feature.</p>
      {resend.error ? <Alert variant="error">{resend.error}</Alert> : null}
      {resend.sent && !resend.error ? (
        <Alert variant="success">
          {VERIFY_MESSAGES.sent} {VERIFY_MESSAGES.checkInbox}
        </Alert>
      ) : null}
      <div className="so-email-verify-dialog__actions">
        <Button
          variant="primary"
          type="button"
          className="so-btn--icon"
          disabled={!email || resend.sending || resend.cooldown > 0}
          aria-busy={resend.sending || undefined}
          onClick={() => email && void resend.send(email)}
        >
          {resend.sending ? (
            'Sending…'
          ) : (
            <>
              <RefreshCw size={18} /> Resend Verification Email
            </>
          )}
        </Button>
        <Button type="button" className="so-btn--outline" onClick={() => navigate('/verify-email')}>
          Go to Verification
        </Button>
      </div>
      {resend.cooldown > 0 ? <ResendCooldownNote seconds={resend.cooldown} /> : null}
      <button type="button" className="so-email-verify-dialog__signout" onClick={signOut}>
        <LogOut size={16} aria-hidden="true" /> Sign out
      </button>
    </Dialog>
  );
}
