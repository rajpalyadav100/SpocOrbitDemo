import { useCallback, useEffect, useRef, useState } from 'react';
import { showToast } from '../../../components/Toast';
import { copyText } from '../../fixes/lib/code';
import { copyRecommendationSuggestion } from '../../../api/recommendationsApi';
import { recErrorMessage } from './lib';

// FE-ON-011: one write at a time. `run` ignores a second call while the first is in flight (duplicate-submission guard), shows the toast on success and
// keeps the error text for the dialog or alert that started it. The caller reloads from the backend through `onDone`; nothing is patched locally.

export function useRecAction(onDone?: () => void) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const lock = useRef(false);
  const doneRef = useRef(onDone);
  useEffect(() => {
    doneRef.current = onDone;
  });

  const run = useCallback(async (fn: () => Promise<unknown>, success: string): Promise<boolean> => {
    if (lock.current) return false;
    lock.current = true;
    setBusy(true);
    setError(null);
    try {
      await fn();
      showToast(success);
      doneRef.current?.();
      return true;
    } catch (e) {
      setError(recErrorMessage(e));
      return false;
    } finally {
      lock.current = false;
      setBusy(false);
    }
  }, []);

  const clearError = useCallback(() => setError(null), []);

  /** Copies the suggestion text the server returns; the server records the copy. */
  const copySuggestion = useCallback(
    (websiteId: string, id: string) =>
      run(async () => {
        const text = await copyRecommendationSuggestion(websiteId, id);
        if ((await copyText(text)) !== 'copied') throw new Error('Copy is not available in this browser.');
      }, 'Suggestion copied.'),
    [run],
  );

  return { busy, error, run, clearError, copySuggestion };
}
