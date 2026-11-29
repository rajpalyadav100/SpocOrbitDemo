import { useEffect, useState, type ReactNode } from 'react';
import { Link, Navigate } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { ArrowRight, BookOpen, Headset, RefreshCw, Rocket } from '../../components/icons';
import { CONTACT_PATH } from '../../components/publicNav';
import { DASHBOARD_PATH } from '../../routes/paths';
import { AboutImage } from '../about/AboutImage';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { refreshCurrentUser } from './authSlice';
import { EmailVerifiedDetails } from './EmailVerifiedDetails';
import { ForgotHelpPanel } from './ForgotHelpPanel';
import { verificationStatusOf } from './verificationMessages';
import {
  VERIFIED_CTA,
  VERIFIED_GUIDE,
  VERIFIED_HELP,
  VERIFIED_HERO as H,
  VERIFIED_IMAGE,
  VERIFIED_NEXT as N,
} from './emailVerifiedContent';

type Load = 'loading' | 'ready' | 'error';

/**
 * AUTH-002: Email Verification Success page (/email-verified), inside PublicLayout (shared header and footer) and behind
 * ProtectedRoute (signed-out visitors go to /login and come back here). The account is re-read from /v1/auth/me on
 * every visit, so email, status and verification time are always the backend's values — never query parameters.
 * The page never calls verify-email, so the already-verified case renders the same success view.
 */
export function EmailVerifiedSuccessPage() {
  const dispatch = useAppDispatch();
  const user = useAppSelector((state) => state.auth.user);
  const [load, setLoad] = useState<Load>('loading');
  const [error, setError] = useState<string | null>(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    let cancelled = false;
    setLoad('loading');
    setError(null);
    dispatch(refreshCurrentUser())
      .unwrap()
      .then(() => {
        if (!cancelled) setLoad('ready');
      })
      .catch((message: unknown) => {
        if (cancelled) return;
        setError(typeof message === 'string' ? message : null);
        setLoad('error');
      });
    return () => {
      cancelled = true;
    };
  }, [dispatch, attempt]);

  // State 5: an unverified account never sees success; the Verify Your Email page offers a new link.
  if (load === 'ready' && user && verificationStatusOf(user) !== 'verified') {
    return <Navigate to="/verify-email" replace />;
  }

  const status = user?.accountStatus;
  const active = status === 'active';
  // State 7: the backend reports a non-active account. Missing status (older API) claims nothing either way.
  const restricted = status !== undefined && !active;
  const lines = active ? H.lines : restricted ? H.restrictedLines : H.lines.slice(0, 1);

  let account: ReactNode;
  if (load === 'loading') {
    account = <p className="so-verified-hero__state" role="status">{H.loading}</p>;
  } else if (load === 'error' || !user) {
    // State 6: friendly message and retry; no account details are shown.
    account = (
      <div className="so-verified-hero__state">
        <Alert variant="error">{error ?? 'Something went wrong. Please try again.'}</Alert>
        <button type="button" className="so-home-btn so-home-btn--outline" onClick={() => setAttempt((n) => n + 1)}>
          <RefreshCw size={18} /> {H.retry}
        </button>
      </div>
    );
  } else {
    account = (
      <>
        <EmailVerifiedDetails email={user.email} accountStatus={status} verifiedAt={user.emailVerifiedAt} />
        {restricted ? (
          <Link to={CONTACT_PATH} className="so-home-btn so-home-btn--primary so-verified-hero__cta">
            <Headset size={22} /> {VERIFIED_HELP.cta}
          </Link>
        ) : (
          <Link to={DASHBOARD_PATH} className="so-home-btn so-home-btn--primary so-verified-hero__cta">
            {H.dashboard} <ArrowRight size={24} />
          </Link>
        )}
      </>
    );
  }

  return (
    <div className="so-home so-mkt so-forgot so-verified">
      <section className="so-verified-hero" aria-labelledby="so-verified-title">
        <div className="so-public-container">
          <AboutImage {...VERIFIED_IMAGE} priority className="so-verified-hero__img" />
          <h1 id="so-verified-title" className="so-verified-hero__title">
            {H.titleLead}
            <span className="so-forgot-hero__accent">{H.titleAccent}</span>
          </h1>
          {load === 'ready' && user ? (
            <p className="so-verified-hero__description">
              {lines.map((line) => (
                <span key={line} className="so-verified-hero__line">{line}</span>
              ))}
            </p>
          ) : null}
          {account}
        </div>
      </section>

      <section className="so-verified-next" aria-labelledby="so-verified-next-title">
        <div className="so-public-container">
          <h2 id="so-verified-next-title" className="so-verified-next__title">{N.title}</h2>
          <p className="so-verified-next__description">{N.description}</p>
          <ul className="so-verified-next__grid">
            {N.cards.map(({ title, description, cta, to, icon: Icon }) => (
              <li key={title} className="so-verified-next__card">
                <span className="so-verified-next__icon" aria-hidden="true">
                  <Icon size={40} strokeWidth={1.8} />
                </span>
                <h3 className="so-verified-next__card-title">{title}</h3>
                <p className="so-verified-next__card-text">{description}</p>
                <Link to={to} className="so-home-btn so-home-btn--outline so-verified-next__btn">
                  {cta} <ArrowRight size={18} />
                </Link>
              </li>
            ))}
          </ul>
        </div>
      </section>

      <ForgotHelpPanel
        content={VERIFIED_HELP}
        id="so-verified-help-title"
        secondary={
          <Link to={VERIFIED_GUIDE.to} className="so-home-btn so-home-btn--outline so-forgot-help__cta">
            <BookOpen size={22} /> {VERIFIED_GUIDE.label}
          </Link>
        }
      />
      <FeatureFinalCta content={VERIFIED_CTA} icon={<Rocket size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}
