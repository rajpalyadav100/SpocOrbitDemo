import { Link } from 'react-router-dom';
import { ArrowRight } from '../../components/icons';
import type { QuickAccessItem } from './helpContent';

/** FE-HELP-001 §3: one quick access card; the whole card is the link. */
export function QuickAccessCard({ item: { title, description, icon: Icon, to } }: { item: QuickAccessItem }) {
  return (
    <Link to={to} className="so-help-quick">
      <span className="so-help-quick__icon" aria-hidden="true"><Icon size={40} strokeWidth={1.6} /></span>
      <span className="so-help-quick__body">
        <h3 className="so-help-quick__title">{title}</h3>
        <span className="so-help-quick__description">{description}</span>
      </span>
      <ArrowRight size={18} className="so-help-quick__arrow" />
    </Link>
  );
}
