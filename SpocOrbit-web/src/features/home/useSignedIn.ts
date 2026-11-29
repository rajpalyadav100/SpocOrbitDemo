import { useAppSelector } from '../../app/hooks';
import { TRIAL_PATH } from '../../components/publicNav';
import { DASHBOARD_PATH } from '../../routes/paths';

/** FE-HOME-001: the homepage never waits for the session check; it only adjusts CTA targets once a session is known. */
export function useSignedIn(): boolean {
  return useAppSelector((s) => s.auth.status === 'authenticated');
}

/** Start Free Trial target: registration when signed out, the app when signed in. */
export function useTrialPath(): string {
  return useSignedIn() ? DASHBOARD_PATH : TRIAL_PATH;
}
