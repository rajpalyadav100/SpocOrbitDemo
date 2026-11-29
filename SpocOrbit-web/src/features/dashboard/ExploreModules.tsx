import { Link } from 'react-router-dom';
import { ArrowRight, Layers, Search, type IconComponent } from '../../components/icons';

const MODULES: { label: string; text: string; to: string; icon: IconComponent }[] = [
  { label: 'On-Page SEO', text: 'Find and fix on-page SEO issues', to: '/on-page-seo', icon: Search },
];

/** FE-DASH-001: shortcuts to existing module routes. Each destination enforces its own access. */
export function ExploreModules() {
  return (
    <section aria-labelledby="dash-explore-title" className="so-dash__explore">
      <h3 id="dash-explore-title" className="so-dash__widget-title">
        <span className="so-dash__widget-icon" aria-hidden="true"><Layers /></span>
        Explore Modules
      </h3>
      <ul className="so-dash__modules">
        {MODULES.map(({ label, text, to, icon: Icon }) => (
          <li key={label}>
            <Link to={to} className="so-dash__module">
              <span className="so-dash__module-icon" aria-hidden="true"><Icon /></span>
              <span className="so-dash__module-text"><strong>{label}</strong><span>{text}</span></span>
              <ArrowRight aria-hidden="true" />
            </Link>
          </li>
        ))}
      </ul>
    </section>
  );
}
