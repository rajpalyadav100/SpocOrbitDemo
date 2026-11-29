import { AboutImage } from '../about/AboutImage';
import { ForgotPasswordCard } from './ForgotPasswordCard';
import { FORGOT_HERO as H, FORGOT_IMAGE } from './forgotPasswordContent';

/** FE-AUTH-FP-001 §4 + §7: centred heading, then the Reset Password card beside the approved illustration. */
export function ForgotPasswordHero() {
  return (
    <section className="so-forgot-hero" aria-labelledby="so-forgot-title">
      <div className="so-public-container">
        <h1 id="so-forgot-title" className="so-forgot-hero__title">
          {H.titleLead}
          <span className="so-forgot-hero__accent">{H.titleAccent}</span>
        </h1>
        <p className="so-forgot-hero__description">{H.description}</p>
        <div className="so-forgot-hero__grid">
          <ForgotPasswordCard />
          <div className="so-forgot-hero__visual">
            <AboutImage {...FORGOT_IMAGE} priority className="so-forgot-hero__img" />
          </div>
        </div>
      </div>
    </section>
  );
}
