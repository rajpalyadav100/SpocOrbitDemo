import { Link } from 'react-router-dom';
import { ArrowRight } from '../../components/icons';
import { CONTACT_PATH } from '../../components/publicNav';
import { AboutImage } from '../about/AboutImage';
import { NEED_HELP as N } from './helpContent';
import { SupportOptions } from './SupportOptions';

/** FE-HELP-001 §6: Need More Help? panel (checklist and Contact Support CTA, approved support illustration). */
export function NeedMoreHelp() {
  return (
    <section className="so-help-need" aria-labelledby="so-help-need-title">
      <div className="so-help-need__copy">
        <h2 id="so-help-need-title" className="so-help-title so-help-need__title">
          {N.titleLead}<span className="so-home-accent">{N.titleAccent}</span>
        </h2>
        <SupportOptions />
        <Link to={CONTACT_PATH} className="so-home-btn so-home-btn--primary so-help-need__cta">
          {N.cta} <ArrowRight size={18} />
        </Link>
      </div>
      <div className="so-help-need__visual" aria-hidden="true">
        <AboutImage {...N.image} className="so-help-need__img" />
      </div>
    </section>
  );
}
