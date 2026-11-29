import type { CookieProvider } from './cookieContent';

/**
 * FE-LEGAL-003 §5: the four third-party provider logo cards, in the approved order. Informational only: no links and
 * no connection / consent status.
 */
export function ThirdPartyProviderCards({ providers }: { providers: readonly CookieProvider[] }) {
  return (
    <ul className="so-cookie-providers" aria-label="Third-party services">
      {providers.map((p) => (
        <li key={p.name} className="so-cookie-providers__card">
          {/* alt="" — the provider name is the visible text beside it. A logo not yet supplied (see NOTES) is hidden, never shown broken. */}
          <img
            src={p.logo}
            alt=""
            width={28}
            height={28}
            loading="lazy"
            decoding="async"
            className="so-cookie-providers__logo"
            onError={(e) => { e.currentTarget.hidden = true; }}
          />
          <span className="so-cookie-providers__name">{p.name}</span>
        </li>
      ))}
    </ul>
  );
}
