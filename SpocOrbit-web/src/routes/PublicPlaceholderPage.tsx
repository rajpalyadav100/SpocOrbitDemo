import { Link } from 'react-router-dom';
import { TRIAL_PATH } from '../components/publicNav';

/** FE-HOME-001: "coming soon" page for public destinations (About, Blog, legal…) that have no content yet. */
export function PublicPlaceholderPage({ title }: { title: string }) {
  return (
    <section className="so-public-container so-public-placeholder">
      <h1 className="so-public-placeholder__title">{title}</h1>
      <p className="so-text-muted">This page is coming soon.</p>
      <div className="so-public-placeholder__actions">
        <Link to="/" className="so-home-btn so-home-btn--outline">Back to home</Link>
        <Link to={TRIAL_PATH} className="so-home-btn so-home-btn--primary">Start Free Trial</Link>
      </div>
    </section>
  );
}
