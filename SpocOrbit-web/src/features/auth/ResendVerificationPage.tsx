import { useEffect, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { isEmail, isValid, type Errors } from './validation';
import { AuthShell } from './AuthShell';
import { EnvelopeBadgeIllustration, ResendCooldownNote } from './AuthStatus';
import { useResendVerification } from './useResendVerification';
import { VERIFY_MESSAGES } from './verificationMessages';
import { Field } from '../../components/Field';
import { Button } from '../../components/Button';
import { Alert } from '../../components/Alert';
import { ArrowLeft, Mail, RefreshCw } from '../../components/icons';

/**
 * AUTH-002 Screen 6 (/verify-email/resend), also the recovery action of the expired and invalid screens.
 * Calls POST /v1/auth/resend-verification with a fresh request (an old token is never reused). The
 * feedback is generic so it does not reveal whether the account exists; the countdown is advisory and
 * the backend rate limit stays authoritative.
 */
export function ResendVerificationPage() {
  const signedInEmail = useAppSelector((state) => state.auth.user?.email);
  const [email, setEmail] = useState(signedInEmail ?? '');
  const [errors, setErrors] = useState<Errors>({});
  const resend = useResendVerification();

  // Prefill once the session check finishes, without overwriting what the user typed.
  useEffect(() => {
    if (signedInEmail) setEmail((current) => current || signedInEmail);
  }, [signedInEmail]);

  const validate = (): Errors => {
    const e: Errors = {};
    if (!email.trim()) e.email = 'Email is required.';
    else if (!isEmail(email)) e.email = 'Enter a valid email address.';
    return e;
  };

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    const found = validate();
    setErrors(found);
    if (!isValid(found)) {
      document.getElementById('email')?.focus();
      return;
    }
    await resend.send(email.trim(), { generic: true });
  };

  return (
    <AuthShell
      illustration={<EnvelopeBadgeIllustration badge={RefreshCw} />}
      title="Resend verification email"
      subtitle="Enter your registered email address to receive a new verification link."
    >
      {resend.error ? <Alert variant="error">{resend.error}</Alert> : null}
      {resend.sent && !resend.error ? <Alert variant="success">{VERIFY_MESSAGES.acceptedGeneric}</Alert> : null}
      <form onSubmit={handleSubmit} noValidate>
        <Field
          label="Email address"
          labelHidden
          name="email"
          type="email"
          autoComplete="email"
          placeholder="Email address"
          icon={<Mail size={18} />}
          value={email}
          error={errors.email}
          onChange={(e) => setEmail(e.target.value)}
        />
        <Button
          variant="primary"
          type="submit"
          className="w-100"
          disabled={resend.sending || resend.cooldown > 0}
          aria-busy={resend.sending || undefined}
        >
          {resend.sending ? 'Sending…' : 'Resend Email'}
        </Button>
      </form>
      {resend.cooldown > 0 ? <ResendCooldownNote seconds={resend.cooldown} /> : null}
      <Link to="/login" className="so-auth__back">
        <ArrowLeft size={16} /> Back to Sign In
      </Link>
    </AuthShell>
  );
}
