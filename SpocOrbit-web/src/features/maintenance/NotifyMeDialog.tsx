import { useRef, useState, type FormEvent } from 'react';
import { Dialog } from '../../components/Dialog';
import { Field } from '../../components/Field';
import { Alert } from '../../components/Alert';
import { toErrorMessage } from '../../api/client';
import { subscribeToMaintenanceNotification } from '../../api/systemApi';
import { isEmail } from '../auth/validation';
import { NOTIFY_DIALOG as D, NOTIFY_STORAGE_KEY } from './maintenanceContent';

interface Errors {
  email?: string;
}

function validate(email: string): Errors {
  if (!email.trim()) return { email: D.required };
  if (!isEmail(email)) return { email: D.invalid };
  return {};
}

const readConfirmed = (): string | null => {
  try {
    return window.sessionStorage.getItem(NOTIFY_STORAGE_KEY);
  } catch {
    return null;
  }
};

const rememberConfirmed = (email: string): void => {
  try {
    window.sessionStorage.setItem(NOTIFY_STORAGE_KEY, email);
  } catch {
    /* storage unavailable: the backend still prevents duplicates */
  }
};

/**
 * FE-MNT-001 §7/§11: registers an email for the "we're back" notification through the backend.
 * Success is shown only after the backend confirms; a registration already confirmed in this tab is shown again
 * instead of asking twice (the backend also de-duplicates).
 */
export function NotifyMeDialog({ onClose }: { onClose: () => void }) {
  const [email, setEmail] = useState('');
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [confirmed, setConfirmed] = useState<string | null>(() => (readConfirmed() ? D.success : null));
  const busy = useRef(false);

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (busy.current) return;
    const found = validate(email);
    setErrors(found);
    setFormError(null);
    if (found.email) return;

    busy.current = true;
    setSaving(true);
    try {
      const res = await subscribeToMaintenanceNotification(email.trim());
      rememberConfirmed(email.trim());
      setConfirmed(res.message || D.success);
    } catch (err) {
      setFormError(toErrorMessage(err));
    } finally {
      busy.current = false;
      setSaving(false);
    }
  };

  return (
    <Dialog title={D.title} onClose={onClose} className="so-mnt-dialog" showClose>
      {confirmed ? (
        <>
          <Alert variant="success">{confirmed}</Alert>
          <div className="so-dialog__foot">
            <button type="button" className="so-home-btn so-home-btn--primary" onClick={onClose}>{D.close}</button>
          </div>
        </>
      ) : (
        <form noValidate onSubmit={(e) => void onSubmit(e)}>
          <p className="so-mnt-dialog__intro">{D.intro}</p>
          {formError && <Alert variant="error">{formError}</Alert>}
          <Field
            label={D.label}
            name="maintenance-notify-email"
            type="email"
            value={email}
            placeholder={D.placeholder}
            autoComplete="email"
            required
            disabled={saving}
            error={errors.email}
            onChange={(e) => setEmail(e.target.value)}
          />
          <div className="so-dialog__foot">
            <button type="submit" className="so-home-btn so-home-btn--primary" disabled={saving} aria-busy={saving || undefined}>
              {saving ? D.saving : D.submit}
            </button>
            <button type="button" className="so-home-btn so-home-btn--outline" onClick={onClose} disabled={saving}>
              {D.cancel}
            </button>
          </div>
        </form>
      )}
    </Dialog>
  );
}
