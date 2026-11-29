import { useCallback, useState } from 'react';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { checkSystemStatus } from '../ui/uiSlice';

/**
 * FE-MNT-001: the page's "Check System Status" action. One request at a time (the thunk's `condition` plus the
 * disabled button); `checked` is set once the visitor has asked, so the result message only appears after a click.
 * No polling: checks run on page load (MaintenanceGate) and on demand.
 */
export function useSystemStatusCheck() {
  const dispatch = useAppDispatch();
  const { info, status } = useAppSelector((s) => s.ui.maintenance);
  const [checked, setChecked] = useState(false);

  const check = useCallback(() => {
    setChecked(true);
    void dispatch(checkSystemStatus());
  }, [dispatch]);

  return {
    info,
    loading: status === 'loading',
    failed: status === 'error',
    checked,
    /** Only a successful answer saying maintenance is off counts as restored. */
    restored: info?.active === false,
    check,
  };
}
