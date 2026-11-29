import { useRef, useState, type FormEvent } from 'react';
import { Link, Navigate, useLocation } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { login } from './authSlice';
import { focusFirstError, isEmail, isValid, type Errors } from './validation';
import { Field } from '../../components/Field';
import { PasswordField } from '../../components/PasswordField';
import { Button } from '../../components/Button';
import { Alert } from '../../components/Alert';
import { SocialButtons } from '../../components/SocialButtons';
import { ArrowRight, Mail, Rocket } from '../../components/icons';
import { TRIAL_PATH } from '../../components/publicNav';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { DASHBOARD_PATH } from '../../routes/paths';
import { LoginShowcase } from './LoginShowcase';
import { LoginTrustStrip } from './LoginTrustStrip';
import { LOGIN_CTA, LOGIN_HEADING, configuredProviders } from './loginContent';
import { LOGIN_ERRORS, oauthErrorMessage } from './loginErrors';
import { safeReturnPath } from './safeReturnPath';

interface LocationState {
  registered?: boolean;
  /** UTH-001: set when a password change ended the session. */
  passwordChanged?: boolean;
  email?: string;
  /** Set by ProtectedRoute; validated by safeReturnPath before use. */
  from?: { pathname?: unknown; search?: unknown; hash?: unknown };
}

// UTH-001: "Remember me" keeps only the email address (never a password or token) on this device.
const REMEMBERED_EMAIL_KEY = 'spocorbit.auth.rememberedEmail';
const FIELD_ORDER = ['email', 'password'];

function readRememberedEmail(): string {
  try {
    return localStorage.getItem(REMEMBERED_EMAIL_KEY) ?? '';
  } catch {
    return '';
  }
}

function writeRememberedEmail(email: string | null): void {
  try {
    if (email) localStorage.setItem(REMEMBERED_EMAIL_KEY, email);
    else localStorage.removeItem(REMEMBERED_EMAIL_KEY);
  } catch {
    /* storage unavailable: remember-me is a convenience only */
  }
}

/** FE-LOGIN-001: public sign-in page (inside PublicLayout) — login card, showcase, trust strip and final CTA. */
export function LoginPage() {
  const dispatch = useAppDispatch();
  const location = useLocation();
  const state = (location.state ?? {}) as LocationState;
  const authStatus = useAppSelector((s) => s.auth.status);
  const oauthError = new URLSearchParams(location.search).get('error');
  const returnPath = safeReturnPath(state.from) ?? DASHBOARD_PATH;

  const [remembered] = useState(readRememberedEmail);
  const [email, setEmail] = useState(state.email ?? remembered);
  const [password, setPassword] = useState('');
  const [rememberMe, setRememberMe] = useState(Boolean(remembered));
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const inFlight = useRef(false);
  const submitting = authStatus === 'loading';

  // Signed-in visitors (and a just-completed sign-in) go to the safe return path or the dashboard.
  if (authStatus === 'authenticated') return <Navigate to={returnPath} replace />;

  const validate = (): Errors => {
    const e: Errors = {};
    if (!email.trim()) e.email = 'Email is required.';
    else if (!isEmail(email)) e.email = 'Enter a valid email address.';
    if (!password) e.password = 'Password is required.';
    return e;
  };

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    if (inFlight.current) return; // FE-LOGIN-001: one request per sign-in, even on a double click
    setFormError(null);
    const found = validate();
    setErrors(found);
    if (!isValid(found)) {
      focusFirstError(found, FIELD_ORDER);
      return;
    }

    inFlight.current = true;
    try {
      // The password is sent exactly as typed (never trimmed); only the email is normalised.
      await dispatch(login({ email: email.trim(), password })).unwrap();
      writeRememberedEmail(rememberMe ? email.trim() : null);
    } catch (message) {
      setFormError(typeof message === 'string' ? message : LOGIN_ERRORS.generic);
      inFlight.current = false;
    }
  };

  return (
    <div className="so-login">
      <section className="so-login-hero" aria-labelledby="so-login-title">
        <div className="so-public-container so-login-hero__grid">
          <div className="so-login-card">
            <h1 id="so-login-title" className="so-login-card__title">
              {LOGIN_HEADING.title} <span className="so-login__accent">{LOGIN_HEADING.accent}</span>
            </h1>
            <p className="so-login-card__description">{LOGIN_HEADING.description}</p>

            {state.registered ? <Alert variant="success">Account created. Please sign in.</Alert> : null}
            {state.passwordChanged ? (
              <Alert variant="success">Password changed. Please sign in with your new password.</Alert>
            ) : null}
            {oauthError ? <Alert variant="error">{oauthErrorMessage(oauthError)}</Alert> : null}
            {formError ? <Alert variant="error">{formError}</Alert> : null}

            <form className="so-login-card__form" onSubmit={handleSubmit} noValidate aria-busy={submitting}>
              <Field
                label="Work Email"
                name="email"
                type="email"
                autoComplete="username"
                placeholder="Enter your email"
                icon={<Mail size={20} />}
                required
                value={email}
                error={errors.email}
                onChange={(e) => setEmail(e.target.value)}
              />
              <PasswordField
                label="Password"
                name="password"
                autoComplete="current-password"
                placeholder="Enter your password"
                required
                value={password}
                error={errors.password}
                onChange={(e) => setPassword(e.target.value)}
              />
              <div className="so-auth__row so-login-card__row">
                <div className="form-check so-auth__remember">
                  <input
                    id="rememberMe"
                    type="checkbox"
                    className="form-check-input"
                    checked={rememberMe}
                    onChange={(e) => setRememberMe(e.target.checked)}
                  />
                  <label className="form-check-label" htmlFor="rememberMe">
                    Remember me
                  </label>
                </div>
                <Link to="/forgot-password" className="so-login-card__link">Forgot password?</Link>
              </div>
              <Button variant="primary" type="submit" className="w-100 so-btn--icon so-login-card__submit" disabled={submitting}>
                {submitting ? (
                  'Signing in…'
                ) : (
                  <>
                    <ArrowRight size={22} /> Sign In
                  </>
                )}
              </Button>
            </form>

            <SocialButtons providers={configuredProviders()} layout="stacked" disabled={submitting} />

            <p className="so-login-card__signup">
              Don't have an account?{' '}
              <Link to={TRIAL_PATH} className="so-login-card__link">Sign Up Free</Link>
            </p>
          </div>
          <LoginShowcase />
        </div>
      </section>
      <LoginTrustStrip />
      <FeatureFinalCta content={LOGIN_CTA} icon={<Rocket size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}
