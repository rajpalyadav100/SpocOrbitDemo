import { useCallback, useEffect, useRef, useState } from 'react';
import { showToast } from '../../../components/Toast';
import { perfErrorMessage } from './lib';

// FE-ON-012-F1: one write at a time. `run` ignores a second call while the first is in flight (duplicate-submission guard), shows the toast on
// success and keeps the error text for the alert or dialog that started it. The caller reloads from the backend through `onDone`; nothing is patched locally.

export function usePerfAction(onDone?: () => void, mapError: (e: unknown) => string = perfErrorMessage) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const lock = useRef(false);
  const doneRef = useRef(onDone);
  useEffect(() => {
    doneRef.current = onDone;
  });

  const run = useCallback(async (fn: () => Promise<unknown>, success?: string): Promise<boolean> => {
    if (lock.current) return false;
    lock.current = true;
    setBusy(true);
    setError(null);
    try {
      await fn();
      if (success) showToast(success);
      doneRef.current?.();
      return true;
    } catch (e) {
      setError(mapError(e));
      return false;
    } finally {
      lock.current = false;
      setBusy(false);
    }
  }, []);

  const clearError = useCallback(() => setError(null), []);
  return { busy, error, run, clearError };
}
