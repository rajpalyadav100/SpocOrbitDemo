import type { ReactNode } from 'react';
import { Logo } from '../../components/Logo';
import { ToastRegion } from '../../components/Toast';

interface AuthShellProps {
  /** Optional: result screens render their own heading through AuthStatus (UTH-001). */
  title?: string;
  subtitle?: ReactNode;
  /** UTH-001: decorative illustration between the logo and the title. */
  illustration?: ReactNode;
  children: ReactNode;
  footer?: ReactNode;
  /** AUTH-002: wider card for two-column forms (Register: fields + password policy side by side). */
  wide?: boolean;
}

/** Centered card layout shared by the sign-in, register and reset screens. */
export function AuthShell({ title, subtitle, illustration, children, footer, wide }: AuthShellProps) {
  return (
    <div className="so-auth">
      <div className={`so-auth__card${wide ? ' so-auth__card--wide' : ''}`}>
        <div className="so-auth__brand">
          <Logo height={56} />
        </div>
        {illustration ? (
          <div className="so-auth__illustration" aria-hidden="true">
            {illustration}
          </div>
        ) : null}
        {title ? <h1 className="so-auth__title">{title}</h1> : null}
        {subtitle ? <p className="so-auth__subtitle">{subtitle}</p> : null}
        {children}
        {footer ? <div className="so-auth__footer">{footer}</div> : null}
      </div>
      {/* UTH-001: auth screens had no toast region; password flows announce results here. */}
      <ToastRegion />
    </div>
  );
}
