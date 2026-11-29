import { useEffect, useRef, type ReactNode } from 'react';
import { Info, Lock, Mail, type IconComponent } from '../../components/icons';
import { cooldownMessage } from './verificationMessages';

interface AuthStatusProps {
  /** AUTH-002: `brand` for the purple "Already verified" icon. */
  tone: 'success' | 'danger' | 'brand';
  icon: IconComponent;
  title: string;
  children: ReactNode;
  /** Highlighted note under the body (e.g. link expiry). */
  info?: ReactNode;
  /** Primary action (button or link styled as a button). */
  action: ReactNode;
  /** Optional secondary link under the action. */
  secondary?: ReactNode;
  /** Heading level: h1 on auth screens, h2 inside an app page that already has a page header. */
  headingLevel?: 'h1' | 'h2';
}

/**
 * UTH-001: result screen used by Request Sent, Reset Success, Link Expired, Invalid Link and
 * Change Password Success. The heading takes focus so screen readers announce the new state.
 */
export function AuthStatus({ tone, icon: Icon, title, children, info, action, secondary, headingLevel = 'h1' }: AuthStatusProps) {
  const headingRef = useRef<HTMLHeadingElement>(null);
  const Heading = headingLevel;
  useEffect(() => {
    headingRef.current?.focus();
  }, []);

  return (
    <div className="so-auth-status">
      <div className={`so-auth-status__icon so-auth-status__icon--${tone}`} aria-hidden="true">
        <Icon size={56} strokeWidth={1.75} />
      </div>
      <Heading ref={headingRef} tabIndex={-1} className="so-auth__title">
        {title}
      </Heading>
      <div className="so-auth-status__body">{children}</div>
      {info ? (
        <div className="so-auth__info">
          <Info size={26} aria-hidden="true" />
          <p>{info}</p>
        </div>
      ) : null}
      <div className="so-auth-status__actions">
        {action}
        {secondary}
      </div>
    </div>
  );
}

/** UTH-001: envelope-with-lock illustration (Forgot Password). Composed from the shared icon set. */
export function EnvelopeLockIllustration() {
  return (
    <span className="so-auth__envelope">
      <Mail size={76} strokeWidth={1.5} />
      <span className="so-auth__envelope-lock">
        <Lock size={16} />
      </span>
    </span>
  );
}

/** AUTH-002: envelope with a small badge icon (Check Your Email, Resend, Verify-to-continue dialog). */
export function EnvelopeBadgeIllustration({ badge: Badge, tone = 'brand' }: { badge: IconComponent; tone?: 'brand' | 'warning' }) {
  return (
    <span className={`so-auth__envelope${tone === 'warning' ? ' so-auth__envelope--warning' : ''}`} aria-hidden="true">
      <Mail size={76} strokeWidth={1.5} />
      <span className="so-auth__envelope-lock">
        <Badge size={16} />
      </span>
    </span>
  );
}

/** AUTH-002: resend cooldown note (Figma Screen 6). Not a live region, so the countdown is not read out every second. */
export function ResendCooldownNote({ seconds }: { seconds: number }) {
  return (
    <div className="so-auth__info so-auth__info--cooldown">
      <Info size={26} aria-hidden="true" />
      <p>{cooldownMessage(seconds)}</p>
    </div>
  );
}

/** UTH-001: padlock illustration (Set a new password). */
export function LockIllustration() {
  return (
    <span className="so-auth__lock">
      <Lock size={48} strokeWidth={1.75} />
    </span>
  );
}
