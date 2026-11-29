import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { PaidFeatureNotice } from '../../components/PaidFeatureNotice';
import { PAID_FEATURE, usePlanFeature } from '../billing/usePlanFeature';
import { useAppSelector } from '../../app/hooks';
import { getAuditNotificationPreferences, saveAuditNotificationPreferences } from '../../api/auditNotificationApi';
import type { AnPreferences } from '../../types/auditNotification';
import { useSelectedWebsite } from './hooks';
import { ONPAGE_PATH, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { canChangeStatus } from './linksImages/lib';
import { useRequest } from './pageFacts/hooks';
import { usePerfAction } from './performance/usePerfAction';
import { useUnsavedGuard } from './recommendations/useUnsavedGuard';
import { AuditMonitoringNav, RequestState } from './auditMonitoring/Bits';
import { ViewOnlyNote } from './auditSchedule/Bits';
import { auditErrorMessage, isAdminRole, notificationHistoryPath } from './auditSchedule/lib';

/** Labelled checkbox row (the repo's `so-toggle-row` markup; the whole row is the label, so the control has an accessible name). */
function Toggle({ id, label, hint, checked, disabled, onChange }: { id: string; label: string; hint?: string; checked: boolean; disabled?: boolean; onChange: (v: boolean) => void }) {
  // GAP-02: the hint is a description, not part of the label, so the switch's accessible name is just `label`.
  const hintId = hint ? `${id}-hint` : undefined;
  return (
    <div className="so-toggle-row">
      <div>
        <label className="so-toggle-row__label d-block" htmlFor={id}>{label}</label>
        {hint && <div id={hintId} className="so-text-muted so-small">{hint}</div>}
      </div>
      <input id={id} type="checkbox" checked={checked} disabled={disabled} aria-describedby={hintId} onChange={(e) => onChange(e.target.checked)} />
    </div>
  );
}

type EventKey = 'auditCompleted' | 'auditPartial' | 'auditFailed' | 'newIssues' | 'resolvedIssues' | 'regressedIssues' | 'scheduledRun' | 'weeklySummary';
const EVENT_ROWS: ReadonlyArray<{ key: EventKey; label: string; hint?: string }> = [
  { key: 'auditCompleted', label: 'Audit completed' },
  { key: 'auditPartial', label: 'Audit partially completed' },
  { key: 'auditFailed', label: 'Audit failed' },
  { key: 'newIssues', label: 'New issues detected' },
  { key: 'resolvedIssues', label: 'Issues resolved' },
  { key: 'regressedIssues', label: 'Regressed issues detected' },
  { key: 'scheduledRun', label: 'Scheduled run notices', hint: 'Sent to organization administrators.' },
  { key: 'weeklySummary', label: 'Weekly performance summary' },
];

/**
 * FE-ON-013-F2.5: the signed-in user's own audit and issue notification preferences (the backend has no user id in the route and no recipient list:
 * emails go to each member's own address). Draft vs saved, one save at a time; the saved values are the backend's response.
 */
export function AuditNotificationsPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const req = useRequest('an-prefs', (signal) => getAuditNotificationPreferences(signal));
  const [saved, setSaved] = useState<AnPreferences | null>(null);
  const [draft, setDraft] = useState<AnPreferences | null>(null);
  const action = usePerfAction(undefined, auditErrorMessage);

  useEffect(() => {
    if (req.data) { setSaved(req.data); setDraft(req.data); }
  }, [req.data]);

  const dirty = !!saved && !!draft && JSON.stringify(saved) !== JSON.stringify(draft);
  const guard = useUnsavedGuard(dirty);
  const canEdit = canChangeStatus(roles ?? []);
  const busy = action.busy;
  // PLAN-FREE-001: notification emails use a paid email provider; saved choices are kept and apply again after an upgrade.
  const emailLocked = usePlanFeature(PAID_FEATURE.email).locked;

  const submit = async () => {
    if (!draft || busy || !canEdit) return;
    await action.run(async () => {
      const result = await saveAuditNotificationPreferences(draft);
      setSaved(result);
      setDraft(result);
    }, 'Notification preferences saved.');
  };

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-rec so-am">
      <OnPageHeader
        websiteId={website?.id}
        title="Notification Preferences"
        description="Configure alerts for audits, issue changes and performance updates."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, website?.id) }, { label: 'Notifications' }]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <AuditMonitoringNav websiteId={website.id} />
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={(id) => guard.confirmThen(() => selectWebsite(id))} />
              {isAdminRole(roles) && <div className="so-onpage__actions"><Link to={notificationHistoryPath(website.id)} className="btn so-btn so-onpage__btn">Notification History</Link></div>}
            </div>
            <RequestState loading={req.loading && !draft} error={req.error} onRetry={() => req.reload()}>
              {draft && (
                <form noValidate onSubmit={(e) => { e.preventDefault(); void submit(); }} aria-label="Notification preferences">
                  {!canEdit && <ViewOnlyNote what="these preferences" />}
                  <Alert variant="info">These preferences are your own and apply to every website. Emails go to your account address; failure and scheduled-run notices go to administrators.</Alert>
                  {action.error && <Alert variant="error">{action.error}</Alert>}
                  <div className="so-pp__two">
                    <Card>
                      <h3 className="so-card__title">Email notifications</h3>
                      {emailLocked && <PaidFeatureNotice compact title="Email notifications" />}
                      <Toggle id="an-email" label="Enable email notifications" checked={draft.emailEnabled} disabled={!canEdit || busy || emailLocked} onChange={(v) => setDraft({ ...draft, emailEnabled: v })} />
                      {EVENT_ROWS.map((r) => (
                        <Toggle key={r.key} id={`an-${r.key}`} label={r.label} hint={r.hint} checked={draft[r.key]} disabled={!canEdit || busy || !draft.emailEnabled || emailLocked} onChange={(v) => setDraft({ ...draft, [r.key]: v })} />
                      ))}
                    </Card>
                    <Card>
                      <h3 className="so-card__title">In-app notifications</h3>
                      <Toggle id="an-inapp" label="Enable in-app notifications" hint="Your choice is saved now; in-app notifications are not shown anywhere yet." checked={draft.inAppEnabled} disabled={!canEdit || busy} onChange={(v) => setDraft({ ...draft, inAppEnabled: v })} />
                    </Card>
                  </div>
                  <div className="so-rec__btnrow">
                    <Button type="submit" variant="primary" disabled={busy || !dirty || !canEdit}>{busy ? 'Saving…' : 'Save Preferences'}</Button>
                    <Button type="button" disabled={busy || !dirty} onClick={() => setDraft(saved)}>Cancel</Button>
                  </div>
                </form>
              )}
            </RequestState>
          </div>
        )}
      </WebsiteGate>
      {guard.dialog}
    </div>
  );
}
