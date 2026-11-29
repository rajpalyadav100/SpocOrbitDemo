import { AboutImage } from '../about/AboutImage';
import { VerifyEmailCard } from './VerifyEmailCard';
import { VERIFY_HERO as H, VERIFY_IMAGE } from './verifyEmailContent';

/** AUTH-002 §4–6: centred heading, then the Check Your Inbox card beside the approved illustration. */
export function VerifyEmailHero() {
  return (
    <section className="so-forgot-hero so-verify-hero" aria-labelledby="so-verify-title">
      <div className="so-public-container">
        <h1 id="so-verify-title" className="so-forgot-hero__title">
          {H.titleLead}
          <span className="so-forgot-hero__accent">{H.titleAccent}</span>
        </h1>
        <p className="so-forgot-hero__description">{H.description}</p>
        <div className="so-forgot-hero__grid">
          <VerifyEmailCard />
          <div className="so-forgot-hero__visual">
            <AboutImage {...VERIFY_IMAGE} priority className="so-verify-hero__img" />
          </div>
        </div>
      </div>
    </section>
  );
}
