import { RegisterIllustration } from './RegisterIllustration';
import { REGISTER_SHOWCASE } from './registerContent';

/** FE-REG-001 §8–9: right column — illustration, "Start Your Growth Journey" heading and the four benefit cards. */
export function RegisterShowcase() {
  return (
    <div className="so-login-showcase so-register-showcase">
      <div className="so-login-showcase__art so-register-showcase__art">
        <RegisterIllustration />
      </div>
      <h2 className="so-login-showcase__title so-register-showcase__title">
        {REGISTER_SHOWCASE.title} <span className="so-login__accent">{REGISTER_SHOWCASE.accent}</span>
      </h2>
      <ul className="so-login-showcase__cards">
        {REGISTER_SHOWCASE.cards.map(({ title, description, icon: Icon }) => (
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
