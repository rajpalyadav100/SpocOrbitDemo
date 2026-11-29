import { useCallback, useRef, useState } from 'react';
import { showToast } from '../../../components/Toast';
import { runSitemapValidation } from '../../../api/sitemapApi';
import { mdErrorMessage } from '../metadata/lib';
import { stateLabel } from './lib';

// FE-ON-008: Run Analysis (dashboard) and Revalidate Sitemap (detail page). The backend validates a whole audit, so both are the same call.

/**
 * One request at a time: the ref blocks a second click before the re-render. `onDone` runs after a successful response only,
 * so the caller reloads from the backend rather than patching local state.
 */
export function useSitemapRun(websiteId: string | undefined, auditId: string | undefined, onDone: () => void) {
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<{ kind: 'success' | 'error'; text: string } | null>(null);
  const inFlight = useRef(false);

  const run = useCallback(async () => {
    if (!websiteId || !auditId || inFlight.current) return;
    inFlight.current = true;
    setBusy(true);
    setMessage(null);
    try {
      const r = await runSitemapValidation(websiteId, auditId);
      const text = `${r.alreadyInProgress ? 'A validation is already in progress' : 'Validation requested'}. Status: ${stateLabel(r.status)}.`;
      setMessage({ kind: 'success', text });
      showToast(text);
      onDone();
    } catch (e) {
      setMessage({ kind: 'error', text: mdErrorMessage(e) });
      onDone(); // the backend decides eligibility (409), so the page re-reads its state either way
    } finally {
      inFlight.current = false;
      setBusy(false);
    }
  }, [websiteId, auditId, onDone]);

  const clear = useCallback(() => setMessage(null), []);
  return { busy, message, run, clear };
}
