import type { ReactNode } from 'react';
import type { IconComponent } from '../../components/icons';
import { STATS } from './homeContent';

export interface StatItem {
  value: string;
  label: string;
  icon: IconComponent;
}

interface Props {
  /** FE-ABOUT-001: other public pages pass their own approved figures; the homepage uses its defaults. */
  items?: StatItem[];
  label?: string;
  className?: string;
  /** FE-INT-001: optional visible h2 above the strip; it then names the section instead of `label`. Needs `titleId`. */
  title?: ReactNode;
  titleId?: string;
}

/** FE-HOME-001 §6: platform statistics (values must be the approved, verified figures). */
export function StatsStrip({ items = STATS, label = 'Platform statistics', className = '', title, titleId }: Props) {
  const named = title && titleId ? { 'aria-labelledby': titleId } : { 'aria-label': label };
  return (
    <section className={`so-home-section so-home-section--tight${className ? ` ${className}` : ''}`} {...named}>
      <div className="so-public-container">
        {title && titleId && <h2 id={titleId} className="so-home-heading">{title}</h2>}
        <ul className="so-home-stats">
          {items.map(({ value, label: statLabel, icon: Icon }) => (
            <li key={statLabel} className="so-home-stat">
              <span className="so-home-stat__icon" aria-hidden="true"><Icon size={30} /></span>
              <span className="so-home-stat__text">
                <span className="so-home-stat__value">{value}</span>
                <span className="so-home-stat__label">{statLabel}</span>
              </span>
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}
