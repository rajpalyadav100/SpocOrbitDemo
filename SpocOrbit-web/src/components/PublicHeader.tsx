import { useEffect, useRef, useState } from 'react';
import { Link, NavLink, useLocation } from 'react-router-dom';
import { Logo } from './Logo';
import { ChevronDown, Menu, X } from './icons';
import { useAppSelector } from '../app/hooks';
import { DASHBOARD_PATH } from '../routes/paths';
import { ABOUT_PATH, CONTACT_PATH, isResourcePath, isFeaturePath, FEATURE_MENU, RESOURCE_MENU, LOGIN_PATH, PRICING_PATH, TRIAL_PATH, type PublicLink } from './publicNav';

type MenuKey = 'features' | 'resources';

function DropdownItem({ id, label, items, open, active = false, onToggle }: { id: MenuKey; label: string; items: PublicLink[]; open: boolean; active?: boolean; onToggle: (k: MenuKey) => void }) {
  const menuId = `so-public-menu-${id}`;
  return (
    <li className={`so-public-header__item so-public-header__item--dropdown${open ? ' is-open' : ''}`}>
      <button type="button" className={`so-public-header__link${active ? ' is-active' : ''}`} aria-expanded={open} aria-controls={menuId} onClick={() => onToggle(id)}>
        {label} <ChevronDown size={14} className="so-public-header__chevron" />
      </button>
      <ul id={menuId} className="so-public-header__menu" hidden={!open}>
        {items.map((i) => (
          <li key={i.label}>
            <Link to={i.to} className="so-public-header__menu-link">{i.label}</Link>
          </li>
        ))}
      </ul>
    </li>
  );
}

/** FE-HOME-001: public site header (logo, primary navigation, Login / Start Free Trial). Collapses to a menu below 992px. */
export function PublicHeader() {
  const { pathname, hash } = useLocation();
  const signedIn = useAppSelector((s) => s.auth.status === 'authenticated');
  const [mobileOpen, setMobileOpen] = useState(false);
  const [menu, setMenu] = useState<MenuKey | null>(null);
  const navRef = useRef<HTMLElement>(null);

  // Close menus on navigation.
  useEffect(() => {
    setMobileOpen(false);
    setMenu(null);
  }, [pathname, hash]);

  // Esc and outside clicks close an open dropdown.
  useEffect(() => {
    if (!menu) return undefined;
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') setMenu(null); };
    const onClick = (e: MouseEvent) => { if (navRef.current && !navRef.current.contains(e.target as Node)) setMenu(null); };
    document.addEventListener('keydown', onKey);
    document.addEventListener('mousedown', onClick);
    return () => {
      document.removeEventListener('keydown', onKey);
      document.removeEventListener('mousedown', onClick);
    };
  }, [menu]);

  const toggle = (k: MenuKey) => setMenu((m) => (m === k ? null : k));
  const isHome = pathname === '/' && !hash;
  // FE-MKT-001 / FE-MKT-004: /features and the public feature pages highlight the Features menu.
  const isFeaturePage = isFeaturePath(pathname);
  // FE-BLOG-001: the Blog and other Resources pages highlight the Resources menu.
  const isResourcePage = isResourcePath(pathname);
  // FE-LOGIN-001: the Login button is highlighted on the sign-in page.
  const isLoginPage = pathname === LOGIN_PATH && !signedIn;
  // FE-REG-001: Start Free Trial is highlighted on the sign-up page.
  const isTrialPage = pathname === TRIAL_PATH && !signedIn;

  return (
    <header className="so-public-header">
      <div className="so-public-container so-public-header__inner">
        <Link to="/" className="so-public-header__brand" aria-label="SpocOrbit home">
          <Logo height={44} />
        </Link>

        <button
          type="button"
          className="so-public-header__toggle"
          aria-expanded={mobileOpen}
          aria-controls="so-public-nav"
          aria-label={mobileOpen ? 'Close menu' : 'Open menu'}
          onClick={() => setMobileOpen((o) => !o)}
        >
          {mobileOpen ? <X size={24} /> : <Menu size={24} />}
        </button>

        <nav id="so-public-nav" ref={navRef} aria-label="Primary" className={`so-public-header__nav${mobileOpen ? ' is-open' : ''}`}>
          <ul className="so-public-header__list">
            <li className="so-public-header__item">
              <Link to="/" className={`so-public-header__link${isHome ? ' is-active' : ''}`} aria-current={isHome ? 'page' : undefined}>
                Home
              </Link>
            </li>
            <DropdownItem id="features" label="Features" items={FEATURE_MENU} open={menu === 'features'} active={isFeaturePage} onToggle={toggle} />
            <li className="so-public-header__item">
              {/* FE-PRICE-001: Pricing is its own page (was the /#pricing homepage anchor). */}
              <NavLink to={PRICING_PATH} className={({ isActive }) => `so-public-header__link${isActive ? ' is-active' : ''}`}>Pricing</NavLink>
            </li>
            <DropdownItem id="resources" label="Resources" items={RESOURCE_MENU} open={menu === 'resources'} active={isResourcePage} onToggle={toggle} />
            <li className="so-public-header__item">
              <NavLink to={ABOUT_PATH} className={({ isActive }) => `so-public-header__link${isActive ? ' is-active' : ''}`}>About</NavLink>
            </li>
            <li className="so-public-header__item">
              <NavLink to={CONTACT_PATH} className={({ isActive }) => `so-public-header__link${isActive ? ' is-active' : ''}`}>Contact</NavLink>
            </li>
          </ul>
          <div className="so-public-header__actions">
            {/* Signed-in visitors go straight into the app; the labels stay as designed. */}
            <Link
              to={signedIn ? DASHBOARD_PATH : LOGIN_PATH}
              className={`so-home-btn so-home-btn--outline so-home-btn--sm${isLoginPage ? ' is-active' : ''}`}
              aria-current={isLoginPage ? 'page' : undefined}
            >
              Login
            </Link>
            <Link
              to={signedIn ? DASHBOARD_PATH : TRIAL_PATH}
              className={`so-home-btn so-home-btn--primary so-home-btn--sm${isTrialPage ? ' is-active' : ''}`}
              aria-current={isTrialPage ? 'page' : undefined}
            >
              Start Free Trial
            </Link>
          </div>
        </nav>
      </div>
    </header>
  );
}
