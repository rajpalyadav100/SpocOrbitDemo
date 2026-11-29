import { useRef, useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useAppDispatch } from '../../app/hooks';
import { changePassword } from '../../api/authApi';
import { clearSession } from './authSlice';
import { focusFirstError, isValid, type Errors } from './validation';
import { meetsPasswordPolicy } from './passwordPolicy';
import { PASSWORD_MESSAGES, toPasswordError, toastVariantFor } from './passwordMessages';
import { AuthStatus } from './AuthStatus';
import { PageHeader } from '../../components/PageHeader';
import { Card } from '../../components/Card';
import { PasswordField } from '../../components/PasswordField';
import { PasswordPolicy } from '../../components/PasswordPolicy';
import { Button } from '../../components/Button';
import { Alert } from '../../components/Alert';
import { showToast, ToastRegion } from '../../components/Toast';
import { ArrowLeft, CircleCheck, KeyRound } from '../../components/icons';
import { DASHBOARD_PATH } from '../../routes/paths';

const FIELD_ORDER = ['currentPassword', 'newPassword', 'confirmPassword'];
const POLICY_ID = 'change-password-policy';

/**
 * UTH-001 Screens 9 + 10: in-app password change at /settings/password (inside ProtectedRoute + AppShell),
 * laid out like other Account pages (PageHeader + Card). No user id is sent; the session cookie identifies
 * the user. If the backend revokes the current session, the user is sent to sign-in instead.
 */
export function ChangePasswordPage() {
  const dispatch = useAppDispatch();
  const navigate = useNavigate();

  const [current, setCurrent] = useState('');
  const [password, setPassword] = useState('');
  const [confirm, setConfirm] = useState('');
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [done, setDone] = useState(false);
  const inFlight = useRef(false);

  const validate = (): Errors => {
    const e: Errors = {};
    if (!current) e.currentPassword = 'Current password is required.';
    if (!password) e.newPassword = 'New password is required.';
    else if (!meetsPasswordPolicy(password)) e.newPassword = PASSWORD_MESSAGES.policy;
    if (!confirm) e.confirmPassword = 'Please confirm your new password.';
    else if (confirm !== password) e.confirmPassword = PASSWORD_MESSAGES.mismatch;
    return e;
  };

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    if (inFlight.current) return;
    setFormError(null);
    const found = validate();
    setErrors(found);
    if (!isValid(found)) {
      focusFirstError(found, FIELD_ORDER);
      return;
    }

    inFlight.current = true;
    setSubmitting(true);
    try {
      const result = await changePassword(current, password, confirm);
      setCurrent('');
      setPassword('');
      setConfirm('');
      showToast(PASSWORD_MESSAGES.changeSuccess, 6000, 'success');
      if (result.sessionRevoked) {
        // Navigate first so ProtectedRoute doesn't redirect without the message.
        navigate('/login', { replace: true, state: { passwordChanged: true } });
        dispatch(clearSession());
        return;
      }
      setDone(true);
    } catch (err) {
      const failure = toPasswordError(err);
      if (failure.field) {
        const fieldErrors = { [failure.field]: failure.message };
        setErrors(fieldErrors);
        focusFirstError(fieldErrors, FIELD_ORDER);
        showToast(failure.message, 6000, 'error');
      } else {
        setFormError(failure.message);
        showToast(failure.message, 6000, toastVariantFor(failure));
      }
    } finally {
      inFlight.current = false;
      setSubmitting(false);
    }
  };

  return (
    <>
      <PageHeader
        icon={<KeyRound size={26} />}
        title="Change password"
        description="Change your account password. You'll use the new password the next time you sign in."
      />

      <Card>
        {done ? (
          <div className="so-pwd-change__done">
            <AuthStatus
              tone="success"
              icon={CircleCheck}
              title="Password changed successfully!"
              headingLevel="h2"
              action={
                <Link to={DASHBOARD_PATH} className="btn so-btn so-btn--outline so-btn--icon">
                  <ArrowLeft size={18} /> Back to Dashboard
                </Link>
              }
            >
              <p>Your password has been updated for your account.</p>
            </AuthStatus>
          </div>
        ) : (
          <form onSubmit={handleSubmit} noValidate className="so-pwd-change">
            <div className="so-pwd-change__fields">
              {formError ? <Alert variant="error">{formError}</Alert> : null}
              <PasswordField
                label="Current password"
                name="currentPassword"
                autoComplete="current-password"
                placeholder="Enter your current password"
                value={current}
                error={errors.currentPassword}
                onChange={(e) => setCurrent(e.target.value)}
              />
              <PasswordField
                label="New password"
                name="newPassword"
                autoComplete="new-password"
                placeholder="Enter a new password"
                value={password}
                error={errors.newPassword}
                describedBy={POLICY_ID}
                onChange={(e) => setPassword(e.target.value)}
              />
              <PasswordField
                label="Confirm new password"
                name="confirmPassword"
                autoComplete="new-password"
                placeholder="Re-enter the new password"
                value={confirm}
                error={errors.confirmPassword}
                onChange={(e) => setConfirm(e.target.value)}
              />
            </div>
            <aside className="so-pwd-change__policy">
              <PasswordPolicy id={POLICY_ID} password={password} />
            </aside>
            <div className="so-pwd-change__actions">
              <Button variant="primary" type="submit" disabled={submitting} aria-busy={submitting || undefined}>
                {submitting ? 'Updating…' : 'Update Password'}
              </Button>
              <button type="button" className="btn so-btn" onClick={() => navigate(DASHBOARD_PATH)} disabled={submitting}>
                Cancel
              </button>
            </div>
          </form>
        )}
      </Card>
      <ToastRegion />
    </>
  );
}
