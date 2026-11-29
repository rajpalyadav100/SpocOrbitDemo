import { Link } from 'react-router-dom';
import { Plus } from '../../components/icons';
import { IntegrationCard } from './IntegrationCard';
import type { Integration } from './platformFeaturesContent';

interface Props {
  titleLead: string;
  titleAccent: string;
  subtitle: string;
  items: Integration[];
  more: { label: string; to: string };
}

/** FE-MKT-004 §5: "Seamless Integrations" — seven static logo cards and a "More Integrations" link card, in one row. */
export function IntegrationsSection({ titleLead, titleAccent, subtitle, items, more }: Props) {
  return (
    <section className="so-home-section so-mkt-int" aria-labelledby="so-mkt-int-title">
      <div className="so-public-container">
        <h2 id="so-mkt-int-title" className="so-home-heading">
          {titleLead} <span className="so-home-accent">{titleAccent}</span>
        </h2>
        <p className="so-home-subheading">{subtitle}</p>
        <ul className="so-mkt-int__grid">
          {items.map((i) => (
            <li key={i.name}>
              <IntegrationCard {...i} />
            </li>
          ))}
          <li>
            <Link to={more.to} className="so-mkt-int-card so-mkt-int-card--more">
              <span className="so-mkt-int-card__plus" aria-hidden="true"><Plus size={22} /></span>
              <span className="so-mkt-int-card__name">{more.label}</span>
            </Link>
          </li>
        </ul>
      </div>
    </section>
  );
}
