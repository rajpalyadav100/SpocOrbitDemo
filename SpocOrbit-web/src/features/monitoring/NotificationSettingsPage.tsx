import { useEffect, useState } from 'react';
import { PageHeader } from '../../components/PageHeader';
import { Card } from '../../components/Card';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Breadcrumbs } from '../../components/Breadcrumbs';
import { PaidFeatureNotice } from '../../components/PaidFeatureNotice';
import { PAID_FEATURE, usePlanFeature } from '../billing/usePlanFeature';
import { Bell, House, Mail } from '../../components/icons';
import { toErrorMessage } from '../../api/client';
import { getNotificationPreference, updateNotificationPreference } from '../../api/reportsApi';
import type { NotificationPreference } from '../../types/reports';
import { DASHBOARD_PATH } from '../../routes/paths';

export function NotificationSettingsPage() {
  const [pref, setPref] = useState<NotificationPreference | null>(null);
  const [loading, setLoading] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);
  // PLAN-FREE-001: these are emails sent through a paid email provider; saved choices are kept for after an upgrade.
  const emailLocked = usePlanFeature(PAID_FEATURE.email).locked;

  useEffect(() => {
    setLoading(true);
    setError(null);
    getNotificationPreference()
      .then(setPref)
      .catch((e) => setError(toErrorMessage(e)))
      .finally(() => setLoading(false));
  }, []);

  const handleToggle = (key: keyof NotificationPreference) => {
    if (!pref) return;
    setPref({ ...pref, [key]: !pref[key] });
    setSaved(false);
  };

  const handleSave = async () => {
    if (!pref) return;
    setSaving(true);
    setError(null);
    try {
      setPref(await updateNotificationPreference(pref));
      setSaved(true);
      setTimeout(() => setSaved(false), 2500);
    } catch (e) {
      setError(toErrorMessage(e));
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="so-ntf">
      <div className="so-prob-crumbs">
        <House size={16} />
        <Breadcrumbs items={[{ label: 'Home', to: DASHBOARD_PATH }, { label: 'Account' }, { label: 'Notification settings' }]} />
      </div>
      <PageHeader
        icon={<Bell size={26} />}
        title="Notification settings"
        description="Choose what SpocOrbit emails you about."
      />

      {loading && <Card><p className="so-text-muted mb-0">Loading…</p></Card>}
      {error && <Alert variant="error">{error}</Alert>}

      {emailLocked && <PaidFeatureNotice title="Email reports and alerts">Weekly reports and critical alerts are sent through a paid email provider. Reports stay available in the app.</PaidFeatureNotice>}

      {!loading && pref && (
        <Card>
          <label className="so-toggle-row">
            <div className="so-ntf__main">
              <span className="so-ntf__icon" aria-hidden="true"><Mail size={22} /></span>
              <div className="so-ntf__text">
                <div className="so-toggle-row__label">Weekly report</div>
                <div className="so-text-muted so-small">A summary of new, resolved, regressed, and unchanged problems, roughly once a week per website.</div>
              </div>
            </div>
            <input type="checkbox" checked={pref.weeklyReportEnabled} disabled={emailLocked} onChange={() => handleToggle('weeklyReportEnabled')} />
          </label>

          <label className="so-toggle-row">
            <div className="so-ntf__main">
              <span className="so-ntf__icon so-ntf__icon--alert" aria-hidden="true"><Bell size={22} /></span>
              <div className="so-ntf__text">
                <div className="so-toggle-row__label">Critical alerts</div>
                <div className="so-text-muted so-small">An immediate email when a crawl finds a new or regressed high-severity (Error) problem — not for issues that are simply still present.</div>
              </div>
            </div>
            <input type="checkbox" checked={pref.criticalAlertsEnabled} disabled={emailLocked} onChange={() => handleToggle('criticalAlertsEnabled')} />
          </label>

          <div className="so-fix__actions">
            <Button variant="primary" disabled={saving || emailLocked} onClick={handleSave}>
              {saving ? 'Saving…' : saved ? 'Saved!' : 'Save preferences'}
            </Button>
          </div>
        </Card>
      )}
    </div>
  );
}
