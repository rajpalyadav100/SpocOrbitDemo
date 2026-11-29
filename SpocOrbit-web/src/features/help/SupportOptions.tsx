import { Link } from 'react-router-dom';
import { CircleCheck } from '../../components/icons';
import { CONTACT_PATH } from '../../components/publicNav';
import { NEED_HELP, SUPPORT_OPTIONS } from './helpContent';
import { DemoLink } from './DemoLink';

/** FE-HELP-001 §6: support checklist. Chat, ticket and onboarding go to Contact; the demo uses the booking URL. */
export function SupportOptions() {
  return (
    <ul className="so-help-support">
      {SUPPORT_OPTIONS.map(({ label, action }) => (
        <li key={label} className="so-help-support__item">
          <CircleCheck size={20} className="so-help-support__tick" />
          <span className="so-help-support__text">
            {action === 'contact' ? (
              <Link to={CONTACT_PATH} className="so-help-support__link">{label}</Link>
            ) : (
              <DemoLink className="so-help-support__link" noteClassName="so-help-support__note" note={NEED_HELP.demoUnavailable}>
                {label}
              </DemoLink>
            )}
          </span>
        </li>
      ))}
    </ul>
  );
}
