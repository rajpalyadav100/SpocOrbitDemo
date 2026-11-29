import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router-dom';
import { verifyEmail } from '../../api/authApi';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { refreshCurrentUser } from './authSlice';
import { AuthStatus, ResendCooldownNote } from './AuthStatus';
import { useResendVerification } from './useResendVerification';
import { VERIFY_MESSAGES, toVerifyError, verificationStatusOf } from './verificationMessages';
import { inboxLinkFor } from './openInbox';
import { VERIFY_CARD as C, VERIFY_STATUS as S } from './verifyEmailContent';
import { EMAIL_VERIFIED_PATH } from './emailVerifiedContent';
import { Alert } from '../../components/Alert';
import { showToast } from '../../components/Toast';
import { LOGIN_PATH } from '../../components/publicNav';
import { ArrowLeft, ArrowRight, CircleCheck, Clock, Mail, RefreshCw, TriangleAlert } from '../../components/icons';
import { DASHBOARD_PATH } from '../../routes/paths';

type View = 'pending' | 'verifying' | 'failed' | 'verified' | 'alreadyVerified' | 'expired' | 'invalid';
type Outcome = 'verified' | 'alreadyVerified' | 'expired' | 'invalid';

// AUTH-002: tokens are base64url. Anything else is treated as invalid without an API call.
const TOKEN_PATTERN = /^[A-Za-z0-9_-]{16,512}$/;
const FINAL_VIEWS: View[] = ['verified', 'alreadyVerified', 'expired', 'invalid'];
const RESEND_PATH = '/verify-email/resend';

const OUTCOME_TOAST: Record<Outcome, [string, 'success' | 'info' | 'warning' | 'error']> = {
  verified: [VERIFY_MESSAGES.verified, 'success'],
  alreadyVerified: [VERIFY_MESSAGES.alreadyVerified, 'info'],
  expired: [VERIFY_MESSAGES.linkExpired, 'warning'],
  invalid: [VERIFY_MESSAGES.linkInvalid, 'error'],
};

function initialView(token: string | null): View {
  if (token === null) return 'pending';
  return TOKEN_PATTERN.test(token) ? 'verifying' : 'invalid';
}

/** AUTH-002: envelope with green check and purple rays (approved card art), drawn inline. */
function EnvelopeCheckArt() {
  return (
    <svg className="so-verify-card__art" viewBox="0 0 160 120" width="160" height="120" aria-hidden="true" focusable="false">
      <g stroke="#7410fb" strokeWidth="5" strokeLinecap="round">
        <path d="M48 8 l8 14" />
        <path d="M80 2 v16" />
        <path d="M112 8 l-8 14" />
      </g>
      <rect x="18" y="44" width="124" height="72" rx="6" fill="#f3edfe" stroke="#7410fb" strokeWidth="4" />
      <path d="M18 48 L80 84 L142 48" fill="#e8dbfe" stroke="#7410fb" strokeWidth="4" strokeLinejoin="round" />
      <path d="M18 116 L64 78 M142 116 L96 78" stroke="#7410fb" strokeWidth="3" fill="none" />
      <circle cx="80" cy="50" r="22" fill="#22a447" stroke="#fff" strokeWidth="3" />
      <path d="M69 50 l7 7 l14 -14" fill="none" stroke="#fff" strokeWidth="5" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}

/**
 * AUTH-002: Check Your Inbox card of /verify-email, and the target of the emailed link (/verify-email?token=…).
 * Without a token it shows the pending state for the signed-in account (address from /me, read-only).
 * With a token, the token is read once into memory (never stored, logged or put in Redux), sent exactly once — the
 * ref guard also covers StrictMode's double effect — and removed from the address bar once the outcome is final.
 * Success shows only after the backend confirms and the account state has been re-read.
 */
export function VerifyEmailCard() {
  const dispatch = useAppDispatch();
  const navigate = useNavigate();
  const user = useAppSelector((state) => state.auth.user);
  const authStatus = useAppSelector((state) => state.auth.status);
  const signedIn = authStatus === 'authenticated';
  const [params] = useSearchParams();
  const [token, setToken] = useState(() => params.get('token') ?? '');
  const [view, setView] = useState<View>(() => initialView(params.get('token')));
  const [failMessage, setFailMessage] = useState<string | null>(null);
  const started = useRef(false);
  const resend = useResendVerification();

  useEffect(() => {
    if (view !== 'verifying' || started.current) return;
    started.current = true;

    const settle = async (outcome: Outcome) => {
      const [message, variant] = OUTCOME_TOAST[outcome];
      if (outcome === 'verified' || outcome === 'alreadyVerified') {
        // FE-04: refresh the account so newly available permissions apply before success is shown.
        const refreshed = await dispatch(refreshCurrentUser());
        showToast(message, 6000, variant);
        started.current = false;
        setToken('');
        // AUTH-002: success lives on its own page (/email-verified). Signed out → sign in first, then return there.
        if (refreshCurrentUser.fulfilled.match(refreshed)) navigate(EMAIL_VERIFIED_PATH, { replace: true });
        else navigate(LOGIN_PATH, { replace: true, state: { from: { pathname: EMAIL_VERIFIED_PATH } } });
        return;
      }
      showToast(message, 6000, variant);
      started.current = false;
      setView(outcome);
    };

    verifyEmail(token)
      .then((result) => settle(result.status === 'alreadyVerified' ? 'alreadyVerified' : 'verified'))
      .catch((err) => {
        // Expired → expired state; invalid, used, or malformed (422) → invalid state.
        const failure = toVerifyError(err);
        if (failure.kind === 'expired') return settle('expired');
        if (failure.kind === 'network' || failure.kind === 'server' || failure.kind === 'rateLimited') {
          started.current = false;
          // The shared 429 text talks about resending, which is wrong for a verify attempt.
          setFailMessage(failure.kind === 'rateLimited' ? VERIFY_MESSAGES.verifyRateLimited : failure.message);
          setView('failed');
          return;
        }
        return settle('invalid');
      });
  }, [view, token, dispatch, navigate]);

  // FE-07/08: once the outcome is final, forget the token and remove it from the URL so it is never reused.
  useEffect(() => {
    if (!FINAL_VIEWS.includes(view)) return;
    setToken('');
    if (params.has('token')) navigate('/verify-email', { replace: true });
  }, [view, params, navigate]);

  const backToSignIn = (
    <Link to={LOGIN_PATH} className="so-auth__back">
      <ArrowLeft size={16} /> {S.backToSignIn}
    </Link>
  );
  const resendBusy = resend.sending || resend.cooldown > 0;
  // Signed in: resend for the account's own address. Signed out: the Resend screen asks for the address.
  const sendNewLink = user ? (
    <button
      type="button"
      className="so-home-btn so-reset-card__action"
      disabled={resendBusy}
      aria-busy={resend.sending || undefined}
      onClick={() => void resend.send(user.email)}
    >
      {resend.sending ? C.sending : <><RefreshCw size={20} /> {S.newLink}</>}
    </button>
  ) : (
    <Link to={RESEND_PATH} className="so-home-btn so-reset-card__action">
      <RefreshCw size={20} /> {S.newLink}
    </Link>
  );
  const continueAction = (
    <Link to={signedIn ? DASHBOARD_PATH : LOGIN_PATH} className="so-home-btn so-reset-card__action">
      {signedIn ? S.continue : S.signIn} <ArrowRight size={20} />
    </Link>
  );
  const resendFeedback = (
    <>
      {resend.error ? <Alert variant="error">{resend.error}</Alert> : null}
      {resend.sent && !resend.error ? <p className="so-verify-card__sent">{C.sent}</p> : null}
      {resend.cooldown > 0 ? <ResendCooldownNote seconds={resend.cooldown} /> : null}
    </>
  );

  let body: ReactNode;
  if (view === 'verifying' || (view === 'pending' && authStatus === 'checking')) {
    body = (
      <div className="so-auth__checking so-reset-card__checking" role="status">
        <span className="so-spinner" aria-hidden="true" />
        <span>{view === 'verifying' ? C.verifying : C.loading}</span>
      </div>
    );
  } else if (view === 'pending') {
    // FE-01: never show the pending state to an account the backend reports as verified.
    if (user && verificationStatusOf(user) === 'verified') return <Navigate to={DASHBOARD_PATH} replace />;
    const inbox = user ? inboxLinkFor(user.email) : { href: 'mailto:', external: false };
    body = (
      <>
        <EnvelopeCheckArt />
        <h2 id="so-verify-card-title" className="so-verify-card__title">{C.title}</h2>
        {user ? (
          <>
            <p className="so-verify-card__text">{C.sentTo}</p>
            <p className="so-verify-card__email">
              <Mail size={24} strokeWidth={1.8} className="so-verify-card__email-icon" aria-hidden="true" />
              <span className="visually-hidden">{C.emailLabel}: </span>
              <span className="so-verify-card__email-value">{user.email}</span>
            </p>
          </>
        ) : (
          <p className="so-verify-card__text">{C.sentToUnknown}</p>
        )}
        <p className="so-verify-card__text so-verify-card__instructions">{C.instructions}</p>
        <a
          href={inbox.href}
          className="so-home-btn so-reset-card__action so-verify-card__open"
          {...(inbox.external ? { target: '_blank', rel: 'noopener noreferrer' } : {})}
        >
          <Mail size={24} /> {C.openEmail}
          {inbox.external ? <span className="visually-hidden"> {C.newTab}</span> : null}
        </a>
        {inbox.external ? null : <p className="so-text-muted so-verify-card__hint">{C.mailtoHint}</p>}
        <p className="so-verify-card__resend">
          <span>{C.resendLead}</span>{' '}
          {user ? (
            <button
              type="button"
              className="so-verify-card__resend-link"
              disabled={resendBusy}
              aria-busy={resend.sending || undefined}
              onClick={() => void resend.send(user.email)}
            >
              {resend.sending ? C.sending : C.resend}
            </button>
          ) : (
            <Link to={RESEND_PATH} className="so-verify-card__resend-link">{C.resend}</Link>
          )}
        </p>
        {resendFeedback}
      </>
    );
  } else if (view === 'failed') {
    body = (
      <div className="so-reset-card__status">
        <Alert variant="error">{failMessage ?? VERIFY_MESSAGES.server}</Alert>
        <button type="button" className="so-home-btn so-reset-card__action" onClick={() => setView('verifying')}>
          <RefreshCw size={20} /> {S.retry}
        </button>
        {backToSignIn}
      </div>
    );
  } else if (view === 'verified' || view === 'alreadyVerified') {
    const verified = view === 'verified';
    body = (
      <div className="so-reset-card__status">
        <AuthStatus
          tone={verified ? 'success' : 'brand'}
          icon={CircleCheck}
          title={verified ? S.verifiedTitle : S.alreadyTitle}
          headingLevel="h2"
          action={continueAction}
        >
          <p>{verified ? S.verifiedBody(signedIn) : S.alreadyBody(signedIn)}</p>
        </AuthStatus>
      </div>
    );
  } else {
    const expired = view === 'expired';
    body = (
      <div className="so-reset-card__status">
        <AuthStatus
          tone="danger"
          icon={expired ? Clock : TriangleAlert}
          title={expired ? S.expiredTitle : S.invalidTitle}
          headingLevel="h2"
          action={sendNewLink}
          secondary={backToSignIn}
        >
          <p>{expired ? S.expiredBody : S.invalidBody}</p>
        </AuthStatus>
        {resendFeedback}
      </div>
    );
  }

  const isPending = view === 'pending' && authStatus !== 'checking';
  return (
    <section
      className={`so-forgot-card so-verify-card${isPending ? '' : ' so-reset-card so-reset-card--status'}`}
      {...(isPending ? { 'aria-labelledby': 'so-verify-card-title' } : { 'aria-label': C.title })}
    >
      {body}
    </section>
  );
}
