import { Link } from 'react-router-dom';
import { ArrowRight } from '../../components/icons';
import type { MarketingFeature } from './marketingTypes';

interface Props extends MarketingFeature {
  /** FE-MKT-002: icon without the tinted tile. */
  plainIcon?: boolean;
  /** FE-MKT-002: shorter card for the "Ideal For" audiences. */
  compact?: boolean;
}

/**
 * FE-MKT-001: static feature card (icon, title, description) for public feature pages.
 * FE-MKT-004: optional "Learn More" — a link when it has an approved destination, plain text otherwise.
 */
export function MarketingFeatureCard({ title, description, icon: Icon, link, plainIcon = false, compact = false }: Props) {
  const cls = `so-mkt-card${plainIcon ? ' so-mkt-card--plain' : ''}${compact ? ' so-mkt-card--compact' : ''}${link ? ' so-mkt-card--link' : ''}`;
  return (
    <article className={cls}>
      <span className="so-mkt-card__icon" aria-hidden="true"><Icon size={compact ? 24 : 26} strokeWidth={1.75} /></span>
      <h3 className="so-mkt-card__title">{title}</h3>
      <p className="so-mkt-card__description">{description}</p>
      {link && (link.to ? (
        <Link to={link.to} className="so-mkt-card__more" aria-label={`${link.label} about ${title}`}>
          {link.label} <ArrowRight size={16} />
        </Link>
      ) : (
        <span className="so-mkt-card__more is-static">
          {link.label} <ArrowRight size={16} />
        </span>
      ))}
    </article>
  );
}
