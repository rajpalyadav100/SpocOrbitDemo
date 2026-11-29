import { useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { resetPassword, validateResetToken } from '../../api/authApi';
import { focusFirstError, isValid, type Errors } from './validation';
import { meetsPasswordPolicy } from './passwordPolicy';
import { PASSWORD_MESSAGES, toPasswordError, toastVariantFor } from './passwordMessages';
import { AuthStatus } from './AuthStatus';
import { ResetPasswordChecklist } from './ResetPasswordChecklist';
import { RESET_CARD as C, RESET_STATUS as S } from './resetPasswordContent';
import { PasswordField } from '../../components/PasswordField';
import { Button } from '../../components/Button';
import { Alert } from '../../components/Alert';
import { showToast } from '../../components/Toast';
import { LOGIN_PATH } from '../../components/publicNav';
import { ArrowLeft, ArrowRight, CircleCheck, Clock, Lock, Mail, RefreshCw, TriangleAlert } from '../../components/icons';

type View = 'checking' | 'checkFailed' | 'form' | 'success' | 'expired' | 'invalid';

// UTH-001: backend tokens are base64url (32 random bytes). Anything else is rejected without an API call.
const TOKEN_PATTERN = /^[A-Za-z0-9_-]{16,512}$/;
const isWellFormedResetToken = (token: string): boolean => TOKEN_PATTERN.test(token);

const FIELD_ORDER = ['newPassword', 'confirmPassword'];
const CHECKLIST_ID = 'reset-password-policy';
const FORGOT_PATH = '/forgot-password';

/**
 * FE-AUTH-RP-001 §6 (UTH-001 Screens 4–8): Create New Password card, target of the emailed link (/reset-password?token=…).
 * The token is read once into memory (never stored, logged or put in Redux), validated before the form is shown, and
 * stripped from the address bar once the flow reaches a final state. Result states render inside the card slot.
 */
export function ResetPasswordCard() {
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const [token, setToken] = useState(() => params.get('token') ?? '');
  const [view, setView] = useState<View>(() => (isWellFormedResetToken(token) ? 'checking' : 'invalid'));
  const [checkError, setCheckError] = useState<string | null>(null);
  const [maskedEmail, setMaskedEmail] = useState<string | null>(null);

  const [password, setPassword] = useState('');
  const [confirm, setConfirm] = useState('');
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const inFlight = useRef(false);

  // FE-05: validate the link before showing the form. The masked email is only taken from a valid result.
  useEffect(() => {
    if (view !== 'checking') return;
    let cancelled = false;
    validateResetToken(token)
      .then((result) => {
        if (cancelled) return;
        if (result.status === 'valid') {
          setMaskedEmail(result.maskedEmail ?? null);
          setView('form');
        } else if (result.status === 'expired') {
          showToast(PASSWORD_MESSAGES.linkExpired, 6000, 'warning');
          setView('expired');
        } else {
          showToast(PASSWORD_MESSAGES.linkInvalid, 6000, 'error');
          setView('invalid');
        }
      })
      .catch((err) => {
        if (cancelled) return;
        const failure = toPasswordError(err);
        if (failure.kind === 'expired' || failure.kind === 'invalid') {
          showToast(failure.message, 6000, toastVariantFor(failure));
          setView(failure.kind);
        } else {
          setCheckError(failure.message);
          setView('checkFailed');
        }
      });
    return () => {
      cancelled = true;
    };
  }, [view, token]);

  // FE-07/08: once the flow is final, forget the token and remove it from the URL so it can't be reused.
  useEffect(() => {
    if (view !== 'expired' && view !== 'invalid' && view !== 'success') return;
    setToken('');
    setMaskedEmail(null);
    if (params.has('token')) navigate('/reset-password', { replace: true });
  }, [view, params, navigate]);

  const validate = (): Errors => {
    const e: Errors = {};
    if (!password) e.newPassword = 'New password is required.';
    else if (!meetsPasswordPolicy(password)) e.newPassword = PASSWORD_MESSAGES.policy;
    if (!confirm) e.confirmPassword = 'Please confirm your new password.';
    else if (confirm !== password) e.confirmPassword = PASSWORD_MESSAGES.mismatch;
    return e;
  };

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    if (inFlight.current) return;
    setFormError(null);
    const found = validate();
    setErrors(found);
    if (!isValid(found)) {
      focusFirstError(found, FIELD_ORDER);
      return;
    }

    inFlight.current = true;
    setSubmitting(true);
    try {
      await resetPassword(token, password, confirm);
      setPassword('');
      setConfirm('');
      showToast(PASSWORD_MESSAGES.resetSuccess, 6000, 'success');
      setView('success');
    } catch (err) {
      const failure = toPasswordError(err);
      if (failure.kind === 'expired' || failure.kind === 'invalid') {
        setPassword('');
        setConfirm('');
        showToast(failure.message, 6000, toastVariantFor(failure));
        setView(failure.kind);
      } else if (failure.field === 'newPassword') {
        setErrors({ newPassword: failure.message });
        focusFirstError({ newPassword: failure.message }, FIELD_ORDER);
      } else {
        setFormError(failure.message);
        showToast(failure.message, 6000, toastVariantFor(failure));
      }
    } finally {
      inFlight.current = false;
      setSubmitting(false);
    }
  };

  const backToSignIn = (
    <Link to={LOGIN_PATH} className="so-auth__back">
      <ArrowLeft size={16} /> {S.backToSignIn}
    </Link>
  );
  const requestNewLink = (
    <Link to={FORGOT_PATH} className="so-home-btn so-reset-card__action">
      <RefreshCw size={20} /> {S.newLink}
    </Link>
  );

  let body: ReactNode;
  if (view === 'checking') {
    body = (
      <div className="so-auth__checking so-reset-card__checking" role="status">
        <span className="so-spinner" aria-hidden="true" />
        <span>{C.checking}</span>
      </div>
    );
  } else if (view === 'checkFailed') {
    body = (
      <div className="so-reset-card__status">
        <Alert variant="error">{checkError ?? PASSWORD_MESSAGES.server}</Alert>
        <button type="button" className="so-home-btn so-reset-card__action" onClick={() => setView('checking')}>
          <RefreshCw size={20} /> {S.retry}
        </button>
        {backToSignIn}
      </div>
    );
  } else if (view === 'expired' || view === 'invalid') {
    const expired = view === 'expired';
    body = (
      <div className="so-reset-card__status">
        <AuthStatus
          tone="danger"
          icon={expired ? Clock : TriangleAlert}
          title={expired ? S.expiredTitle : S.invalidTitle}
          headingLevel="h2"
          action={requestNewLink}
          secondary={backToSignIn}
        >
          <p>{expired ? S.expiredBody : S.invalidBody}</p>
        </AuthStatus>
      </div>
    );
  } else if (view === 'success') {
    body = (
      <div className="so-reset-card__status">
        <AuthStatus
          tone="success"
          icon={CircleCheck}
          title={S.successTitle}
          headingLevel="h2"
          action={
            <Link to={LOGIN_PATH} className="so-home-btn so-reset-card__action">
              {S.successAction} <ArrowRight size={20} />
            </Link>
          }
        >
          <p>{S.successBody}</p>
        </AuthStatus>
      </div>
    );
  } else {
    body = (
      <>
        <div className="so-reset-card__head">
          <span className="so-reset-card__icon" aria-hidden="true">
            <Lock size={30} strokeWidth={1.9} />
          </span>
          <div>
            <h2 id="so-reset-card-title" className="so-reset-card__title">{C.title}</h2>
            <p className="so-reset-card__description">{C.description}</p>
          </div>
        </div>

        {maskedEmail ? (
          <div className="so-reset-email">
            <Mail size={30} strokeWidth={1.8} className="so-reset-email__icon" aria-hidden="true" />
            <dl className="so-reset-email__text">
              <dt className="so-reset-email__label">{C.emailLabel}</dt>
              <dd className="so-reset-email__value">{maskedEmail}</dd>
            </dl>
          </div>
        ) : null}

        {formError ? <Alert variant="error">{formError}</Alert> : null}

        <form onSubmit={handleSubmit} noValidate>
          <PasswordField
            label={C.newLabel}
            name="newPassword"
            autoComplete="new-password"
            placeholder={C.newPlaceholder}
            required
            requiredMark
            value={password}
            error={errors.newPassword}
            describedBy={CHECKLIST_ID}
            onChange={(e) => setPassword(e.target.value)}
          />
          <PasswordField
            label={C.confirmLabel}
            name="confirmPassword"
            autoComplete="new-password"
            placeholder={C.confirmPlaceholder}
            required
            requiredMark
            value={confirm}
            error={errors.confirmPassword}
            onChange={(e) => setConfirm(e.target.value)}
          />
          <ResetPasswordChecklist id={CHECKLIST_ID} password={password} />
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
                <Lock size={22} /> {C.submit}
              </>
            )}
          </Button>
        </form>
      </>
    );
  }

  return (
    <section
      className={`so-forgot-card so-reset-card${view === 'form' ? '' : ' so-reset-card--status'}`}
      {...(view === 'form' ? { 'aria-labelledby': 'so-reset-card-title' } : { 'aria-label': C.title })}
    >
      {body}
    </section>
  );
}
