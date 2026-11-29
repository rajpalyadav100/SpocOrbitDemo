import { Link } from 'react-router-dom';
import type { IconComponent } from './icons';

interface StatCardProps {
  label: string;
  value: number | string;
  icon?: IconComponent;
  /** FE-DASH-001: makes the whole card a link to an existing page. */
  to?: string;
  /** FE-DASH-001: shows a placeholder while the figure loads. */
  loading?: boolean;
}

/** A single headline figure with an optional icon. Flat admin style. */
export function StatCard({ label, value, icon: Icon, to, loading }: StatCardProps) {
  const body = (
    <>
      {Icon ? (
        <span className="so-stat__icon">
          <Icon />
        </span>
      ) : null}
      <span>
        <span className="so-stat__value d-block">{loading ? '…' : value}</span>
        <span className="so-stat__label">{label}</span>
      </span>
    </>
  );
  if (to) {
    return (
      <Link to={to} className="so-stat so-stat--link" aria-busy={loading || undefined}>
        {body}
      </Link>
    );
  }
  return <div className="so-stat" aria-busy={loading || undefined}>{body}</div>;
}
