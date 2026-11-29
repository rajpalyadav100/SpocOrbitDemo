import { Link } from 'react-router-dom';
import { ArrowRight, Headset, Loader, RefreshCw } from '../../components/icons';
import { SERVER_ERROR_ACTIONS as A, SERVER_ERROR_CARDS } from './serverErrorContent';

/**
 * FE-500-001 §5–6: four quick-navigation cards and the two primary actions.
 * Each card's arrow is the real control (a Link, or a button for Try Again), stretched over the whole card, so a card
 * is one tab stop while its h2/p stay valid HTML (headings can't live inside a <button>).
 * Both Try Again controls share one handler and one busy state, so repeated clicks run a single retry.
 */
export function ServerErrorCards({ retrying, failed, onRetry }: {
  retrying: boolean;
  failed: boolean;
  onRetry: () => void;
}) {
  return (
    <section className="so-500-nav" aria-label="What you can do next">
      <div className="so-public-container">
        <ul className="so-500-cards">
          {SERVER_ERROR_CARDS.map(({ title, description, icon: Icon, to, retry }) => (
            <li key={title} className="so-500-card">
              <span className="so-500-card__icon" aria-hidden="true"><Icon size={48} strokeWidth={1.8} /></span>
              <h2 className="so-500-card__title">{title}</h2>
              <p className="so-500-card__description">{description}</p>
              {retry ? (
                <button
                  type="button"
                  className="so-500-card__arrow"
                  aria-label={title}
                  onClick={onRetry}
                  disabled={retrying}
                  aria-busy={retrying || undefined}
                >
                  <ArrowRight size={20} strokeWidth={2.2} />
                </button>
              ) : (
                <Link to={to ?? '/'}className="so-500-card__arrow" aria-label={title}>
                  <ArrowRight size={20} strokeWidth={2.2} />
                </Link>
              )}
            </li>
          ))}
        </ul>
        <div className="so-500-actions">
          <button
            type="button"
            className="so-home-btn so-home-btn--primary so-500-actions__btn"
            onClick={onRetry}
            disabled={retrying}
            aria-busy={retrying || undefined}
          >
            {retrying ? <Loader size={26} className="so-500-spin" /> : <RefreshCw size={26} strokeWidth={2.2} />}
            {retrying ? A.retrying : A.retry}
          </button>
          <Link to={A.supportTo} className="so-home-btn so-home-btn--outline so-500-actions__btn">
            <Headset size={26} strokeWidth={2.2} /> {A.support}
          </Link>
        </div>
        <p className="so-500-actions__status" role="status">{failed ? A.retryFailed : ''}</p>
      </div>
    </section>
  );
}
