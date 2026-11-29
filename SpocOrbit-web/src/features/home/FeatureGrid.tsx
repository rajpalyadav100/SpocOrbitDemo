import { Link } from 'react-router-dom';
import { FEATURES } from './homeContent';
import { useSignedIn } from './useSignedIn';
import { TRIAL_PATH } from '../../components/publicNav';

/** FE-HOME-001 §4: six feature cards. Signed in → the module page; signed out → registration (modules are protected). */
export function FeatureGrid() {
  const signedIn = useSignedIn();
  return (
    <section id="features" className="so-home-section so-home-features" aria-labelledby="so-home-features-title">
      <div className="so-public-container">
        <h2 id="so-home-features-title" className="so-home-heading">
          {FEATURES.titleLead} <span className="so-home-accent">{FEATURES.titleAccent}</span>
        </h2>
        <p className="so-home-subheading">{FEATURES.subtitle}</p>
        <ul className="so-home-features__grid">
          {FEATURES.cards.map(({ title, description, icon: Icon, to }) => (
            <li key={title}>
              <Link to={signedIn ? to : TRIAL_PATH} className="so-home-feature">
                <span className="so-home-feature__icon"><Icon size={24} /></span>
                <div className="so-home-feature__text">
                  <h3 className="so-home-feature__title">{title}</h3>
                  <span className="so-home-feature__description">{description}</span>
                </div>
              </Link>
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}
