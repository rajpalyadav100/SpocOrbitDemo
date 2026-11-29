import type { ReactNode } from 'react';
import type { PreviewMenuItem } from './marketingTypes';

interface Props {
  /** Accessible description of the whole illustration (the inner markup is hidden from assistive tech). */
  label: string;
  menu: PreviewMenuItem[];
  activeIndex: number;
  title: string;
  /** FE-MKT-004: optional (the Platform Features previews show no site). */
  site?: string;
  /** Non-interactive element on the right of the header (e.g. "Run New Audit", "Last 30 Days"). Optional (FE-MKT-004). */
  headAction?: ReactNode;
  children: ReactNode;
}

/**
 * FE-MKT-002: shared frame of the hero dashboard illustrations on public feature pages: logo sidebar, page title,
 * site and a decorative header action. Sample data only, never interactive.
 */
export function MarketingPreviewFrame({ label, menu, activeIndex, title, site, headAction, children }: Props) {
  return (
    <figure className="so-mkt-preview" aria-label={label}>
      <div className="so-mkt-preview__frame" aria-hidden="true">
        <aside className="so-mkt-preview__side">
          <img className="so-mkt-preview__logo" src="/brand/spocorbit-logo.png" alt="" width={86} height={19} />
          <ul className="so-mkt-preview__menu">
            {menu.map(({ label: m, icon: Icon }, i) => (
              <li key={m} className={`so-mkt-preview__menu-item${i === activeIndex ? ' is-active' : ''}`}>
                <Icon size={11} /> {m}
              </li>
            ))}
          </ul>
        </aside>

        <div className="so-mkt-preview__body">
          <div className="so-mkt-preview__head">
            <div>
              <p className="so-mkt-preview__title">{title}</p>
              {site && <p className="so-mkt-preview__site">{site}</p>}
            </div>
            {headAction}
          </div>
          {children}
        </div>
      </div>
    </figure>
  );
}
