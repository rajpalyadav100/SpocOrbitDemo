import { Link } from 'react-router-dom';

export interface Crumb {
  label: string;
  /** Omit for plain text (e.g. the current page, or a level with no page of its own). */
  to?: string;
}

/** FE-ON-001: breadcrumb trail. The last crumb is the current page. */
export function Breadcrumbs({ items }: { items: Crumb[] }) {
  return (
    <nav aria-label="Breadcrumb" className="so-breadcrumbs">
      <ol className="so-breadcrumbs__list">
        {items.map((c, i) => {
          const last = i === items.length - 1;
          return (
            <li key={`${i}-${c.label}`} className="so-breadcrumbs__item">
              {c.to && !last ? <Link to={c.to} className="so-link">{c.label}</Link> : <span aria-current={last ? 'page' : undefined}>{c.label}</span>}
            </li>
          );
        })}
      </ol>
    </nav>
  );
}
