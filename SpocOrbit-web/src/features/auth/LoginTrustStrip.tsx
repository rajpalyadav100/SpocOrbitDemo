import { LOGIN_TRUST, type LoginFeature } from './loginContent';

interface TrustStripProps {
  /** FE-REG-001: Sign Up passes its own three items (Free Trial, Flexible Plans, Dedicated Support). */
  items?: LoginFeature[];
  /** Visually hidden section heading. */
  heading?: string;
  /** Keeps the heading id unique per page. */
  id?: string;
}

/** FE-LOGIN-001 §9: full-width light-purple strip — Secure & Private, Fast & Reliable, Trusted by Businesses. */
export function LoginTrustStrip({ items = LOGIN_TRUST, heading = 'Why teams trust SpocOrbit', id = 'so-login-trust-title' }: TrustStripProps) {
  return (
    <section className="so-home-section so-home-section--tight" aria-labelledby={id}>
      <div className="so-public-container">
        <h2 id={id} className="visually-hidden">{heading}</h2>
        <ul className="so-login-trust">
          {items.map(({ title, description, icon: Icon }) => (
            <li key={title} className="so-login-trust__item">
              <span className="so-login-trust__icon" aria-hidden="true">
                <Icon size={44} strokeWidth={1.8} />
              </span>
              <h3 className="so-login-trust__title">{title}</h3>
              <p className="so-login-trust__text">{description}</p>
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}
