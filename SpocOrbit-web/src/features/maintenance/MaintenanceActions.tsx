import { Link } from 'react-router-dom';
import { Bell, Loader, RefreshCw } from '../../components/icons';
import { MAINTENANCE_ACTIONS as A } from './maintenanceContent';

/**
 * FE-MNT-001 §7: Notify Me (opens the registration dialog) and Check System Status. The status result is announced
 * in a polite live region; once the backend reports maintenance has ended, a Continue link leads back into the app.
 */
export function MaintenanceActions({ onNotify, onCheck, loading, failed, checked, restored, continueTo }: {
  onNotify: () => void;
  onCheck: () => void;
  loading: boolean;
  failed: boolean;
  checked: boolean;
  restored: boolean;
  continueTo: string;
}) {
  let message = '';
  if (checked && !loading) message = failed ? A.failed : restored ? A.restored : A.stillActive;

  return (
    <section className="so-mnt-actions" aria-label="Maintenance actions">
      <div className="so-public-container">
        <div className="so-mnt-actions__row">
          <button type="button" className="so-home-btn so-home-btn--primary so-mnt-actions__btn" onClick={onNotify}>
            <Bell size={28} strokeWidth={2} aria-hidden="true" /> {A.notify}
          </button>
          <button
            type="button"
            className="so-home-btn so-home-btn--outline so-mnt-actions__btn"
            onClick={onCheck}
            disabled={loading}
            aria-busy={loading || undefined}
          >
            {loading ? (
              <Loader size={28} className="so-mnt-spin" aria-hidden="true" />
            ) : (
              <RefreshCw size={28} strokeWidth={2.2} aria-hidden="true" />
            )}
            {loading ? A.checking : A.status}
          </button>
        </div>
        <div className="so-mnt-actions__status" role="status">
          {message && <p className="so-mnt-actions__message">{message}</p>}
          {checked && !loading && !failed && restored && (
            <Link to={continueTo} className="so-home-btn so-home-btn--primary so-home-btn--sm">
              {A.continue}
            </Link>
          )}
        </div>
      </div>
    </section>
  );
}
