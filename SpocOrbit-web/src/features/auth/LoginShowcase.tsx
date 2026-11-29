import { LoginIllustration } from './LoginIllustration';
import { LOGIN_SHOWCASE } from './loginContent';

/** FE-LOGIN-001 §8: right column — illustration, "One Place" heading and the three feature cards. */
export function LoginShowcase() {
  return (
    <div className="so-login-showcase">
      <div className="so-login-showcase__art">
        <LoginIllustration />
      </div>
      <h2 className="so-login-showcase__title">
        {LOGIN_SHOWCASE.title} <span className="so-login__accent">{LOGIN_SHOWCASE.accent}</span>
      </h2>
      <ul className="so-login-showcase__cards">
        {LOGIN_SHOWCASE.cards.map(({ title, description, icon: Icon }) => (
          <li key={title} className="so-login-feature">
            <span className="so-login-feature__icon" aria-hidden="true">
              <Icon size={28} />
            </span>
            <div>
              <h3 className="so-login-feature__title">{title}</h3>
              <p className="so-login-feature__text">{description}</p>
            </div>
          </li>
        ))}
      </ul>
    </div>
  );
}
