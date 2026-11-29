import { useEffect, useState } from 'react';
import { GoogleMark, GitHubMark, MicrosoftMark, type IconComponent } from './icons';
import { externalLoginUrl } from '../api/authApi';

export type SocialProvider = 'google' | 'github' | 'microsoft';

const PROVIDERS: Record<SocialProvider, { label: string; Mark: IconComponent }> = {
  google: { label: 'Google', Mark: GoogleMark },
  github: { label: 'GitHub', Mark: GitHubMark },
  microsoft: { label: 'Microsoft', Mark: MicrosoftMark },
};

interface SocialButtonsProps {
  /** UTH-001: which providers to offer (default: all three). */
  providers?: SocialProvider[];
  /** UTH-001: `stacked` renders full-width "Continue with X" buttons (Login Figma). */
  layout?: 'grid' | 'stacked';
  /** FE-LOGIN-001: disable while another sign-in request is in progress. */
  disabled?: boolean;
  /** FE-REG-001: divider text ("Or sign up with" on Sign Up). */
  dividerLabel?: string;
}

/** SSO buttons that start a full-page OAuth redirect to the API. */
export function SocialButtons({ providers = ['google', 'github', 'microsoft'], layout = 'grid', disabled = false, dividerLabel = 'Or continue with' }: SocialButtonsProps) {
  // FE-LOGIN-001: the provider being redirected to; blocks repeat clicks while the page navigates away.
  const [pending, setPending] = useState<SocialProvider | null>(null);

  // Coming back with the browser Back button can restore this page from the back/forward cache: re-enable it.
  useEffect(() => {
    const reset = (event: PageTransitionEvent) => {
      if (event.persisted) setPending(null);
    };
    window.addEventListener('pageshow', reset);
    return () => window.removeEventListener('pageshow', reset);
  }, []);

  if (providers.length === 0) return null;

  const go = (provider: SocialProvider) => {
    if (pending) return;
    setPending(provider);
    window.location.href = externalLoginUrl(provider);
  };

  return (
    <div className={`so-social${layout === 'stacked' ? ' so-social--stacked' : ''}`}>
      <div className="so-social__divider"><span>{dividerLabel}</span></div>
      <div className="so-social__grid">
        {providers.map((provider) => {
          const { label, Mark } = PROVIDERS[provider];
          return (
            <button
              key={provider}
              type="button"
              className="so-social__btn"
              disabled={disabled || pending !== null}
              aria-busy={pending === provider || undefined}
              onClick={() => go(provider)}
            >
              <Mark /> <span>{layout === 'stacked' ? `Continue with ${label}` : label}</span>
            </button>
          );
        })}
      </div>
    </div>
  );
}
