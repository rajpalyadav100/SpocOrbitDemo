import { useState } from 'react';
import { Alert } from './Alert';
import { brand } from '../brand/brand';
import { shouldShowNotice } from './renameNoticeRule';

const FIRST_SEEN_KEY = 'spocorbit.renameNotice.firstSeen';
const DISMISSED_KEY = 'spocorbit.renameNotice.dismissed';
function readState(now: number): boolean {
  try {
    const dismissed = window.localStorage.getItem(DISMISSED_KEY) === '1';
    const raw = window.localStorage.getItem(FIRST_SEEN_KEY);
    const firstSeen = raw === null ? null : Number(raw);
    if (!dismissed && raw === null) window.localStorage.setItem(FIRST_SEEN_KEY, String(now));
    return shouldShowNotice(Number.isFinite(firstSeen) ? firstSeen : null, dismissed, now);
  } catch {
    return true; // storage blocked: show for the session, it can still be dismissed in memory
  }
}

/** One-time, dismissible "new name" notice (FE-REN-001). Text only, no legacy branding. */
export function RenameNotice() {
  const [visible, setVisible] = useState(() => readState(Date.now()));
  if (!visible) return null;

  const dismiss = () => {
    setVisible(false);
    try { window.localStorage.setItem(DISMISSED_KEY, '1'); } catch { /* convenience only */ }
  };

  return (
    <div className="so-rename-notice">
      <Alert variant="info">
        <span>
          We have a new name: welcome to {brand.productName}. Your account, sessions and settings are unchanged.
        </span>
        <button type="button" className="so-rename-notice__close" aria-label="Dismiss notice" onClick={dismiss}>
          ×
        </button>
      </Alert>
    </div>
  );
}
