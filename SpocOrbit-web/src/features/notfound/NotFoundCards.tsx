import { Link } from 'react-router-dom';
import { ArrowRight, House, Search } from '../../components/icons';
import { NOT_FOUND_ACTIONS as A, NOT_FOUND_CARDS } from './notFoundContent';

/**
 * FE-404-001 §5–6: four quick-navigation cards and the two primary actions.
 * Each card is a single link (one tab stop); the arrow pill is its visual button.
 */
export function NotFoundCards() {
  return (
    <section className="so-404-nav" aria-label="Helpful links">
      <div className="so-public-container">
        <ul className="so-404-cards">
          {NOT_FOUND_CARDS.map(({ title, description, to, icon: Icon }) => (
            <li key={title}>
              <Link to={to} className="so-404-card">
                <span className="so-404-card__icon" aria-hidden="true"><Icon size={48} strokeWidth={1.8} /></span>
                <h2 className="so-404-card__title">{title}</h2>
                <p className="so-404-card__description">{description}</p>
                <span className="so-404-card__arrow" aria-hidden="true"><ArrowRight size={20} strokeWidth={2.2} /></span>
              </Link>
            </li>
          ))}
        </ul>
        <div className="so-404-actions">
          <Link to="/" className="so-home-btn so-home-btn--primary so-404-actions__btn">
            <House size={26} strokeWidth={1.9} /> {A.home}
          </Link>
          <Link to={A.searchTo} className="so-home-btn so-home-btn--outline so-404-actions__btn">
            <Search size={26} strokeWidth={2.2} /> {A.search}
          </Link>
        </div>
      </div>
    </section>
  );
}
