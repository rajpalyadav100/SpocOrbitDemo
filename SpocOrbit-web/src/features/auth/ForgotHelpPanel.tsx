import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { CircleHelp, Headset } from '../../components/icons';
import { CONTACT_PATH } from '../../components/publicNav';
import { FORGOT_HELP } from './forgotPasswordContent';

export interface HelpPanelContent {
  title: string;
  description: string;
  cta: string;
}

/**
 * FE-AUTH-FP-001 §9: help panel (help icon left, copy, Contact Support → the existing Contact page).
 * FE-AUTH-RP-001: also used by Set a New Password with its own copy via `content`.
 * AUTH-002 (/email-verified): optional `secondary` action rendered before Contact Support (e.g. Getting Started Guide).
 */
export function ForgotHelpPanel({
  content: H = FORGOT_HELP,
  id = 'so-forgot-help-title',
  secondary,
}: {
  content?: HelpPanelContent;
  id?: string;
  secondary?: ReactNode;
}) {
  const contact = (
    <Link to={CONTACT_PATH} className="so-home-btn so-home-btn--outline so-forgot-help__cta">
      <Headset size={22} /> {H.cta}
    </Link>
  );
  return (
    <section className="so-forgot-section" aria-labelledby={id}>
      <div className="so-public-container">
        <div className="so-forgot-help">
          <span className="so-forgot-help__icon" aria-hidden="true">
            <CircleHelp size={46} strokeWidth={1.8} />
          </span>
          <div className="so-forgot-help__copy">
            <h2 id={id} className="so-forgot-help__title">{H.title}</h2>
            <p className="so-forgot-help__description">{H.description}</p>
          </div>
          {secondary ? (
            <div className="so-forgot-help__actions">
              {secondary}
              {contact}
            </div>
          ) : (
            contact
          )}
        </div>
      </div>
    </section>
  );
}
