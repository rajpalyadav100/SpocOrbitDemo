import { useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { useAppDispatch } from '../../app/hooks';
import { createOrganization } from './organizationSlice';
import { bootstrap } from '../auth/authSlice';
import { PageHeader } from '../../components/PageHeader';
import { Card } from '../../components/Card';
import { Field } from '../../components/Field';
import { Button } from '../../components/Button';
import { Alert } from '../../components/Alert';
import { DASHBOARD_PATH } from '../../routes/paths';

/** Create a new workspace; on success the session switches to it and lands on the dashboard. */
export function CreateOrganizationPage() {
  const dispatch = useAppDispatch();
  const navigate = useNavigate();
  const [name, setName] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [fieldError, setFieldError] = useState<string | undefined>();
  const [busy, setBusy] = useState(false);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setFieldError(undefined);
    if (!name.trim()) {
      setFieldError('Workspace name is required.');
      return;
    }
    setBusy(true);
    try {
      await dispatch(createOrganization(name.trim())).unwrap();
      await dispatch(bootstrap()); // pick up the new org + Owner role
      navigate(DASHBOARD_PATH, { replace: true });
    } catch (message) {
      setError(typeof message === 'string' ? message : 'Could not create the workspace.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <PageHeader eyebrow="Workspaces" title="Create a workspace" description="A workspace keeps a team's websites, members and billing separate." />
      <Card>
        {error ? <Alert variant="error">{error}</Alert> : null}
        <form onSubmit={submit} noValidate style={{ maxWidth: 460 }}>
          <Field
            label="Workspace name"
            name="name"
            placeholder="Acme Inc."
            value={name}
            error={fieldError}
            onChange={(e) => setName(e.target.value)}
          />
          <Button variant="primary" type="submit" disabled={busy}>
            {busy ? 'Creating…' : 'Create workspace'}
          </Button>
        </form>
      </Card>
    </>
  );
}
