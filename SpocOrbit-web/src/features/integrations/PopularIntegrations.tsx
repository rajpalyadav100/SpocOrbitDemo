import { Link } from 'react-router-dom';
import { ArrowRight, Plus } from '../../components/icons';
import { IntegrationConnectCard } from './IntegrationConnectCard';
import { POPULAR_INTEGRATIONS } from './integrationsContent';

/** FE-INT-001 §4: "Popular Integrations" — nine provider cards and the "More Integrations" card, five per row on desktop. */
export function PopularIntegrations() {
  const { titleLead, titleAccent, subtitle, items, more } = POPULAR_INTEGRATIONS;
  return (
    <section className="so-home-section so-int-popular" aria-labelledby="so-int-popular-title">
      <div className="so-public-container">
        <h2 id="so-int-popular-title" className="so-home-heading so-int-heading">
          {titleLead} <span className="so-home-accent">{titleAccent}</span>
        </h2>
        <p className="so-home-subheading so-int-subheading">{subtitle}</p>
        <ul className="so-int-popular__grid">
          {items.map((i) => (
            <li key={i.name}>
              <IntegrationConnectCard {...i} />
            </li>
          ))}
          <li>
            <article className="so-int-card so-int-card--more">
              <span className="so-int-card__logo-wrap">
                <span className="so-int-card__plus" aria-hidden="true"><Plus size={20} /></span>
              </span>
              <h3 className="so-int-card__name">{more.name}</h3>
              <p className="so-int-card__description">{more.description}</p>
              <Link to={more.to} className="so-int-card__more">
                {more.cta}<span className="visually-hidden"> integrations</span> <ArrowRight size={16} aria-hidden="true" />
              </Link>
            </article>
          </li>
        </ul>
      </div>
    </section>
  );
}
