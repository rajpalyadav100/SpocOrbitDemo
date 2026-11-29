import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { ArrowRight } from '../../components/icons';
import { useTrialPath } from '../home/useSignedIn';
import type { FinalCtaContent } from './marketingTypes';

/**
 * FE-MKT-001 §6 / FE-MKT-002 §7: purple gradient banner (icon, copy, trial button), with optional decorative
 * art in the bottom-right corner. Same registration flow as the hero CTA.
 */
export function FeatureFinalCta({ content: c, icon, art, onAction, to, unavailableNote }: {
  content: FinalCtaContent;
  icon: ReactNode;
  art?: ReactNode;
  /** FE-LEGAL-003: when set, the CTA is a button running this action (e.g. open the cookie preference center) instead of the trial link. */
  onAction?: () => void;
  /** FE-LEGAL-004: when set (and no `onAction`), the CTA links to this route instead of the trial path. */
  to?: string;
  /** FE-MNT-001: when set, the CTA is shown but unavailable (aria-disabled, no destination) and this note explains why. */
  unavailableNote?: string;
}) {
  const trialPath = useTrialPath();
  const noteId = 'so-mkt-cta-note';
  return (
    <section className="so-home-section so-home-section--tight" aria-labelledby="so-mkt-cta-title">
      <div className="so-public-container">
        <div className={`so-home-cta so-mkt-cta${art ? ' so-mkt-cta--art' : ''}`}>
          <span className="so-mkt-cta__icon" aria-hidden="true">{icon}</span>
          <div className="so-home-cta__copy">
            <h2 id="so-mkt-cta-title" className="so-home-cta__title">{c.title}</h2>
            <p className="so-home-cta__description">{c.description}</p>
            {unavailableNote && <p id={noteId} className="so-mkt-cta__note">{unavailableNote}</p>}
          </div>
          {unavailableNote ? (
            <button
              type="button"
              className="so-home-btn so-home-btn--light so-home-btn--lg so-mkt-cta__btn--unavailable"
              aria-disabled="true"
              aria-describedby={noteId}
            >
              {c.cta} <ArrowRight size={18} />
            </button>
          ) : onAction ? (
            <button type="button" className="so-home-btn so-home-btn--light so-home-btn--lg" onClick={onAction}>
              {c.cta} <ArrowRight size={18} />
            </button>
          ) : (
            <Link to={to ?? trialPath} className="so-home-btn so-home-btn--light so-home-btn--lg">
              {c.cta} <ArrowRight size={18} />
            </Link>
          )}
          {art}
        </div>
      </div>
    </section>
  );
}
