import { Link, NavLink } from 'react-router-dom';
import { FOOTER_COLUMNS, FOOTER_DESCRIPTION, SOCIAL_LINKS } from './publicNav';

/** FE-HOME-001: public site footer (official logo, description, social links, four link columns). */
export function PublicFooter() {
  return (
    <footer className="so-public-footer">
      <div className="so-public-container so-public-footer__inner">
        <div className="so-public-footer__brand">
          <Link to="/" aria-label="SpocOrbit home" className="so-public-footer__logo">
            {/* The official reversed (white) lockup for dark backgrounds, supplied with the brand assets; same 2040x449 artwork. */}
            <img src="/brand/spocorbit-logo-white.png" alt="SpocOrbit" height={40} width={182} />
          </Link>
          <p className="so-public-footer__description">{FOOTER_DESCRIPTION}</p>
          <ul className="so-public-footer__social" aria-label="Social media">
            {SOCIAL_LINKS.map(({ label, href, icon: Icon }) => (
              <li key={label}>
                {href ? (
                  <a href={href} target="_blank" rel="noopener noreferrer" aria-label={label} className="so-public-footer__social-link">
                    <Icon size={16} />
                  </a>
                ) : (
                  <span className="so-public-footer__social-link" role="img" aria-label={label}>
                    <Icon size={16} />
                  </span>
                )}
              </li>
            ))}
          </ul>
        </div>
        {FOOTER_COLUMNS.map((col) => (
          <nav key={col.title} aria-label={col.title} className="so-public-footer__col">
            <h2 className="so-public-footer__title">{col.title}</h2>
            <ul className="so-public-footer__links">
              {col.links.map((l) => (
                <li key={l.label}>
                  {/* FE-SEC-001: the current page is highlighted (and gets aria-current="page"). */}
                  <NavLink to={l.to} end className={({ isActive }) => `so-public-footer__link${isActive ? ' is-active' : ''}`}>{l.label}</NavLink>
                </li>
              ))}
            </ul>
          </nav>
        ))}
      </div>
    </footer>
  );
}
