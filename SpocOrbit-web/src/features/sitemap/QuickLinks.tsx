import { Link } from 'react-router-dom';
import { Calendar, CircleHelp, Compass, Headset, Rocket } from '../../components/icons';
import { CONTACT_PATH, FAQS_PATH } from '../../components/publicNav';
import { useTrialPath } from '../home/useSignedIn';
import { DemoLink } from '../help/DemoLink';
import { DEMO_UNAVAILABLE, QUICK_LINKS as Q } from './sitemapContent';

/** FE-SITEMAP-001 §7: Quick Links banner (Start Free Trial, Book a Demo, Contact Support, FAQs). */
export function QuickLinks() {
  const trialPath = useTrialPath();
  return (
    <section className="so-sitemap-section" aria-labelledby="so-sitemap-quick-title">
      <div className="so-public-container">
        <div className="so-sitemap-quick">
          <div className="so-sitemap-quick__intro">
            <span className="so-sitemap-quick__icon" aria-hidden="true"><Compass size={40} strokeWidth={1.8} /></span>
            <div>
              <h2 id="so-sitemap-quick-title" className="so-sitemap-quick__title">{Q.title}</h2>
              <p className="so-sitemap-quick__description">{Q.description}</p>
            </div>
          </div>
          <ul className="so-sitemap-quick__actions">
            <li><Link to={trialPath} className="so-sitemap-quick__btn"><Rocket size={20} /> {Q.trial}</Link></li>
            <li>
              <DemoLink className="so-sitemap-quick__btn" noteClassName="so-sitemap-quick__note" note={DEMO_UNAVAILABLE}>
                <Calendar size={20} /> {Q.demo}
              </DemoLink>
            </li>
            <li><Link to={CONTACT_PATH} className="so-sitemap-quick__btn"><Headset size={20} /> {Q.support}</Link></li>
            <li><Link to={FAQS_PATH} className="so-sitemap-quick__btn"><CircleHelp size={20} /> {Q.faqs}</Link></li>
          </ul>
        </div>
      </div>
    </section>
  );
}
