import { Lock } from '../../components/icons';
import { RESET_REQUIREMENTS } from './resetPasswordContent';

/** FE-AUTH-RP-001 §8: full-width Password Requirements panel (four columns with dividers). */
export function ResetRequirements() {
  return (
    <section className="so-forgot-section" aria-labelledby="so-reset-req-title">
      <div className="so-public-container">
        <div className="so-reset-req">
          <h2 id="so-reset-req-title" className="so-reset-req__title">Password Requirements</h2>
          <ul className="so-reset-req__list">
            {RESET_REQUIREMENTS.map((item) => (
              <li key={item.title} className="so-reset-req__item">
                <span className={`so-reset-req__badge${item.badge ? '' : ' so-reset-req__badge--icon'}`} aria-hidden="true">
                  {item.badge ?? <Lock size={40} strokeWidth={1.9} />}
                </span>
                <h3 className="so-reset-req__name">{item.title}</h3>
                <p className="so-reset-req__description">{item.description}</p>
              </li>
            ))}
          </ul>
        </div>
      </div>
    </section>
  );
}
