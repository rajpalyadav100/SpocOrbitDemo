import { useRef, useState, type ChangeEvent, type FormEvent } from 'react';
import { Link, Navigate, useNavigate } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { register } from './authSlice';
import { focusFirstError, isEmail, isValid, type Errors } from './validation';
import { verificationStatusOf } from './verificationMessages';
import { evaluatePassword } from './passwordPolicy';
import { Field } from '../../components/Field';
import { PasswordField } from '../../components/PasswordField';
import { Button } from '../../components/Button';
import { Alert } from '../../components/Alert';
import { SocialButtons } from '../../components/SocialButtons';
import { Buildings, ChartBarsUp, Mail, User, UserPlus, Users } from '../../components/icons';
import { LOGIN_PATH } from '../../components/publicNav';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { DASHBOARD_PATH } from '../../routes/paths';
import { configuredProviders } from './loginContent';
import { LoginTrustStrip } from './LoginTrustStrip';
import { RegisterShowcase } from './RegisterShowcase';
import {
  REGISTER_BENEFITS,
  REGISTER_CTA,
  REGISTER_HEADING,
  REGISTER_LIMITS,
  REGISTER_PASSWORD_HELP,
  workspaceNameFor,
} from './registerContent';
import { REGISTER_ERRORS } from './registerErrors';

const FIELD_ORDER = ['fullName', 'email', 'company', 'password'];
const PASSWORD_HELP_ID = 'register-password-help';
const HAS_LETTER = /\p{L}/u;

type Values = { fullName: string; email: string; company: string; password: string };

/**
 * FE-REG-001: public Sign Up page (inside PublicLayout) — registration card, growth showcase, benefits strip and
 * final CTA, per 26_SpocOrbit SaaS Signup Journey.png. Registration still uses POST /v1/auth/register (AUTH-002):
 * the API signs the new user in as "pending" and emails a verification link.
 */
export function RegisterPage() {
  const dispatch = useAppDispatch();
  const navigate = useNavigate();
  const authStatus = useAppSelector((s) => s.auth.status);

  const [values, setValues] = useState<Values>({ fullName: '', email: '', company: '', password: '' });
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  // One request per registration, even on a double click; stays set after success so the redirect below doesn't race it.
  const inFlight = useRef(false);

  // Already signed-in visitors have an account: send them into the app.
  if (authStatus === 'authenticated' && !inFlight.current) return <Navigate to={DASHBOARD_PATH} replace />;

  const set = (key: keyof Values) => (e: ChangeEvent<HTMLInputElement>) =>
    setValues((v) => ({ ...v, [key]: e.target.value }));

  const validate = (): Errors => {
    const e: Errors = {};
    const fullName = values.fullName.trim();
    const email = values.email.trim();
    const company = values.company.trim();

    if (!fullName) e.fullName = 'Full name is required.';
    else if (!HAS_LETTER.test(fullName)) e.fullName = 'Enter a valid full name.';
    else if (fullName.length > REGISTER_LIMITS.fullName) e.fullName = `Use at most ${REGISTER_LIMITS.fullName} characters.`;

    if (!email) e.email = 'Work email is required.';
    else if (!isEmail(email)) e.email = 'Enter a valid email address.';
    else if (email.length > REGISTER_LIMITS.email) e.email = `Use at most ${REGISTER_LIMITS.email} characters.`;

    if (company.length > REGISTER_LIMITS.company) e.company = `Use at most ${REGISTER_LIMITS.company} characters.`;

    // Same rules as the API's PasswordPolicy (passwordPolicy.ts); every unmet rule is listed.
    if (!values.password) e.password = 'Password is required.';
    else {
      const unmet = evaluatePassword(values.password).filter((r) => !r.met);
      if (unmet.length > 0) {
        e.password = `Password must: ${unmet.map((r) => r.label.charAt(0).toLowerCase() + r.label.slice(1)).join('; ')}.`;
      }
    }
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
    const fullName = values.fullName.trim();
    try {
      // The password is sent exactly as typed and is never stored or logged here.
      const user = await dispatch(
        register({
          displayName: fullName,
          email: values.email.trim(),
          organizationName: workspaceNameFor(fullName, values.company.trim()),
          password: values.password,
        }),
      ).unwrap();
      // AUTH-002: pending accounts go to Check Your Email; never treat them as verified.
      navigate(verificationStatusOf(user) === 'verified' ? DASHBOARD_PATH : '/verify-email', { replace: true });
    } catch (message) {
      // The form keeps its values so the user can retry.
      setFormError(typeof message === 'string' ? message : REGISTER_ERRORS.generic);
      inFlight.current = false;
      setSubmitting(false);
    }
  };

  return (
    <div className="so-login so-register">
      <section className="so-login-hero so-register-hero" aria-labelledby="so-register-title">
        <div className="so-public-container so-login-hero__grid so-register-hero__grid">
          <div className="so-login-card so-register-card">
            <p className="so-register-card__chip">
              <Users size={20} aria-hidden="true" /> {REGISTER_HEADING.chip}
            </p>
            <h1 id="so-register-title" className="so-login-card__title">
              {REGISTER_HEADING.title} <span className="so-login__accent">{REGISTER_HEADING.accent}</span>
            </h1>
            <p className="so-login-card__description">{REGISTER_HEADING.description}</p>

            {formError === REGISTER_ERRORS.emailTaken ? (
              <Alert variant="error">
                {REGISTER_ERRORS.emailTaken}{' '}
                <Link to={LOGIN_PATH} state={{ email: values.email.trim() }} className="so-login-card__link">Sign in</Link>
                {' '}or{' '}
                <Link to="/forgot-password" className="so-login-card__link">reset your password</Link>.
              </Alert>
            ) : formError ? (
              <Alert variant="error">{formError}</Alert>
            ) : null}

            <form className="so-login-card__form" onSubmit={handleSubmit} noValidate aria-busy={submitting}>
              <Field
                label="Full Name"
                name="fullName"
                autoComplete="name"
                placeholder="Enter your full name"
                icon={<User size={20} />}
                required
                requiredMark
                value={values.fullName}
                error={errors.fullName}
                onChange={set('fullName')}
              />
              <Field
                label="Work Email"
                name="email"
                type="email"
                autoComplete="email"
                placeholder="Enter your work email"
                icon={<Mail size={20} />}
                required
                requiredMark
                value={values.email}
                error={errors.email}
                onChange={set('email')}
              />
              <Field
                label="Company / Organization"
                name="company"
                autoComplete="organization"
                placeholder="Enter your company name (optional)"
                icon={<Buildings size={20} />}
                value={values.company}
                error={errors.company}
                onChange={set('company')}
              />
              <div className="so-register-card__password">
                <PasswordField
                  label="Password"
                  name="password"
                  autoComplete="new-password"
                  placeholder="Create a password"
                  required
                  value={values.password}
                  error={errors.password}
                  describedBy={PASSWORD_HELP_ID}
                  onChange={set('password')}
                />
                <p id={PASSWORD_HELP_ID} className="so-register-card__help">{REGISTER_PASSWORD_HELP}</p>
              </div>
              <Button variant="primary" type="submit" className="w-100 so-btn--icon so-login-card__submit" disabled={submitting}>
                {submitting ? (
                  <>
                    <span className="so-spinner" aria-hidden="true" /> Creating account…
                  </>
                ) : (
                  <>
                    <UserPlus size={22} /> Create Free Account
                  </>
                )}
              </Button>
            </form>

            <SocialButtons providers={configuredProviders()} layout="stacked" dividerLabel="Or sign up with" disabled={submitting} />

            <p className="so-login-card__signup">
              Already have an account?{' '}
              <Link to={LOGIN_PATH} className="so-login-card__link">Sign In</Link>
            </p>
          </div>
          <RegisterShowcase />
        </div>
      </section>
      <LoginTrustStrip items={REGISTER_BENEFITS} heading="Why start with SpocOrbit" id="so-register-benefits-title" />
      <FeatureFinalCta content={REGISTER_CTA} icon={<ChartBarsUp size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}
