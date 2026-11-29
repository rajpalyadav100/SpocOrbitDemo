import { useEffect, useRef, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { forgotPassword } from '../../api/authApi';
import { isEmail, isValid, type Errors } from './validation';
import { PASSWORD_MESSAGES, toPasswordError, toastVariantFor } from './passwordMessages';
import { FORGOT_CARD as C } from './forgotPasswordContent';
import { Field } from '../../components/Field';
import { Button } from '../../components/Button';
import { Alert } from '../../components/Alert';
import { showToast } from '../../components/Toast';
import { LOGIN_PATH } from '../../components/publicNav';
import { CircleCheck, Lock, Mail, Send } from '../../components/icons';

/**
 * FE-AUTH-FP-001 §5–6: Reset Password card. Calls the existing UTH-001 POST /v1/auth/forgot-password.
 * The confirmation is generic and never echoes the address, so the page does not reveal whether an account exists.
 * The submitted address lives only in component state (used by Resend); the backend's 429/Retry-After is the cooldown.
 */
export function ForgotPasswordCard() {
  const [email, setEmail] = useState('');
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [submittedEmail, setSubmittedEmail] = useState<string | null>(null);
  const inFlight = useRef(false);
  const successRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (submittedEmail) successRef.current?.focus();
  }, [submittedEmail]);

  const validate = (): Errors => {
    const e: Errors = {};
    if (!email.trim()) e.email = 'Email is required.';
    else if (!isEmail(email)) e.email = 'Enter a valid email address.';
    return e;
  };

  /** One request at a time; returns true when the API accepted it. */
  const send = async (address: string): Promise<boolean> => {
    if (inFlight.current) return false;
    inFlight.current = true;
    setSubmitting(true);
    setFormError(null);
    try {
      await forgotPassword(address);
      return true;
    } catch (err) {
      const failure = toPasswordError(err);
      const message =
        failure.kind === 'rateLimited' || failure.kind === 'network' ? failure.message : PASSWORD_MESSAGES.sendFailed;
      setFormError(message);
      showToast(message, 6000, toastVariantFor(failure));
      return false;
    } finally {
      inFlight.current = false;
      setSubmitting(false);
    }
  };

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    if (inFlight.current) return;
    setFormError(null);
    const found = validate();
    setErrors(found);
    if (!isValid(found)) {
      document.getElementById('email')?.focus();
      return;
    }
    const address = email.trim();
    if (await send(address)) {
      setSubmittedEmail(address);
      setEmail('');
    }
  };

  const handleResend = () => {
    if (submittedEmail) void send(submittedEmail);
  };

  return (
    <section className="so-forgot-card" aria-labelledby="so-forgot-card-title">
      <span className="so-forgot-card__icon" aria-hidden="true">
        <Lock size={32} strokeWidth={1.9} />
      </span>
      <h2 id="so-forgot-card-title" className="so-forgot-card__title">{C.title}</h2>

      {formError ? <Alert variant="error">{formError}</Alert> : null}

      {submittedEmail ? (
        <div ref={successRef} tabIndex={-1} className="so-forgot-card__success" role="status">
          <CircleCheck size={44} className="so-forgot-card__success-icon" />
          <p className="so-forgot-card__success-title">{C.successTitle}</p>
          <p className="so-forgot-card__success-text">{PASSWORD_MESSAGES.resetRequestAccepted}</p>
          <p className="so-forgot-card__hint">{C.spamHint}</p>
          <button
            type="button"
            className="so-home-btn so-home-btn--outline so-home-btn--block so-forgot-card__resend"
            onClick={handleResend}
            disabled={submitting}
            aria-busy={submitting || undefined}
          >
            {submitting ? C.resending : C.resend}
          </button>
        </div>
      ) : (
        <form onSubmit={handleSubmit} noValidate>
          <Field
            label={C.label}
            name="email"
            type="email"
            autoComplete="email"
            placeholder={C.placeholder}
            required
            requiredMark
            icon={<Mail size={22} />}
            value={email}
            error={errors.email}
            onChange={(e) => setEmail(e.target.value)}
          />
          <Button
            variant="primary"
            type="submit"
            className="so-forgot-card__submit"
            disabled={submitting}
            aria-busy={submitting || undefined}
          >
            {submitting ? (
              C.submitting
            ) : (
              <>
                <Send size={22} /> {C.submit}
              </>
            )}
          </Button>
        </form>
      )}

      <p className="so-forgot-card__back">
        <span>
          {C.backLead}{' '}
          <Link to={LOGIN_PATH} className="so-forgot-card__back-link">{C.backLink}</Link>
        </span>
      </p>
    </section>
  );
}
