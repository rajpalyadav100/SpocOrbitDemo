import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { Field } from '../../components/Field';
import { useAppSelector } from '../../app/hooks';
import { getRetentionPolicy, saveRetentionPolicy } from '../../api/auditRetentionApi';
import type { ArPolicy } from '../../types/auditRetention';
import { useSelectedWebsite } from './hooks';
import { ONPAGE_PATH, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { useRequest } from './pageFacts/hooks';
import { usePerfAction } from './performance/usePerfAction';
import { ConfirmDialog } from './recommendations/ConfirmDialog';
import { CheckboxField } from './recommendations/formControls';
import { useUnsavedGuard } from './recommendations/useUnsavedGuard';
import { AuditMonitoringNav, RequestState } from './auditMonitoring/Bits';
import { AdminOnly, When } from './auditSchedule/Bits';
import {
  auditErrorMessage, cleanupHistoryPath, cleanupStatusPath, daysLabel, isAdminRole, retentionDraft, retentionNeedsConfirm, toRetentionRequest, validateRetention,
  type RetentionDraft,
} from './auditSchedule/lib';

/**
 * FE-ON-013-F2.7: audit retention settings (administrators only). The periods are numbers of days; the backend enforces a minimum for each and
 * the plan maximum, and this form checks the same bounds before sending. A change that shortens a period or switches automatic cleanup on asks
 * for confirmation first; the saved policy shown afterwards is the backend's response. Saving creates a website override of the policy.
 */
export function AuditRetentionPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const admin = isAdminRole(roles);
  const req = useRequest(websiteId && admin ? `${websiteId}|ar-policy` : null, (signal) => getRetentionPolicy(websiteId!, signal));
  const [policy, setPolicy] = useState<ArPolicy | null>(null);
  const [draft, setDraft] = useState<RetentionDraft | null>(null);
  const [errors, setErrors] = useState<ReturnType<typeof validateRetention>>({});
  const [confirming, setConfirming] = useState(false);
  const action = usePerfAction(undefined, auditErrorMessage);

  useEffect(() => {
    if (req.data) { setPolicy(req.data); setDraft(retentionDraft(req.data)); setErrors({}); }
  }, [req.data]);

  const dirty = !!policy && !!draft && JSON.stringify(retentionDraft(policy)) !== JSON.stringify(draft);
  const guard = useUnsavedGuard(dirty);
  const busy = action.busy;

  const save = async () => {
    if (!policy || !draft || !websiteId) return;
    const ok = await action.run(async () => {
      const result = await saveRetentionPolicy(websiteId, toRetentionRequest(draft));
      setPolicy(result);
      setDraft(retentionDraft(result));
    }, 'Retention settings saved.');
    if (ok) setConfirming(false);
  };

  const submit = () => {
    if (!policy || !draft || busy) return;
    const found = validateRetention(draft, policy);
    setErrors(found);
    if (Object.keys(found).length > 0) return;
    if (retentionNeedsConfirm(policy, toRetentionRequest(draft))) { action.clearError(); setConfirming(true); } else void save();
  };

  const setDays = (k: 'snapshotRetentionDays' | 'pageDataRetentionDays' | 'comparisonRetentionDays', v: string) => setDraft((d) => (d ? { ...d, [k]: v } : d));
  const next = draft ? toRetentionRequest(draft) : null;

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-rec so-am">
      <OnPageHeader
        websiteId={websiteId}
        title="Audit Retention & Cleanup"
        description="Manage how long audit snapshots and related data are kept."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Retention' }]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <AuditMonitoringNav websiteId={website.id} />
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={(id) => guard.confirmThen(() => selectWebsite(id))} />
              {admin && (
                <div className="so-onpage__actions">
                  <Link to={cleanupStatusPath(website.id)} className="btn so-btn so-onpage__btn">Cleanup Status</Link>
                  <Link to={cleanupHistoryPath(website.id)} className="btn so-btn so-onpage__btn">Cleanup History</Link>
                </div>
              )}
            </div>
            {!admin ? <AdminOnly what="Audit retention" /> : (
              <RequestState loading={req.loading && !policy} error={req.error} onRetry={() => req.reload()}>
                {policy && draft && (
                  <>
                    <form noValidate onSubmit={(e) => { e.preventDefault(); submit(); }} aria-label="Audit retention settings">
                      {action.error && !confirming && <Alert variant="error">{action.error}</Alert>}
                      <div className="so-pp__two">
                        <Card>
                          <h3 className="so-card__title">Retention configuration</h3>
                          <Field label="Audit retention period (days)" name="ar-audit" type="number" value={draft.snapshotRetentionDays} error={errors.snapshotRetentionDays} disabled={busy}
                            onChange={(e) => setDays('snapshotRetentionDays', e.target.value)} />
                          <Field label="Detailed page data retention (days)" name="ar-page" type="number" value={draft.pageDataRetentionDays} error={errors.pageDataRetentionDays} disabled={busy}
                            onChange={(e) => setDays('pageDataRetentionDays', e.target.value)} />
                          <Field label="Comparison history retention (days)" name="ar-comparison" type="number" value={draft.comparisonRetentionDays} error={errors.comparisonRetentionDays} disabled={busy}
                            onChange={(e) => setDays('comparisonRetentionDays', e.target.value)} />
                          <CheckboxField label="Automatic cleanup" name="ar-auto" checked={draft.autoCleanupEnabled} disabled={busy} onChange={(v) => setDraft({ ...draft, autoCleanupEnabled: v })} />
                        </Card>
                        <Card>
                          <h3 className="so-card__title">Retention information</h3>
                          <dl className="so-rec__facts">
                            <div className="so-rec__fact"><dt>Applies to</dt><dd>{policy.source === 'Website' ? 'This website (override)' : policy.source === 'Organization' ? 'Organization policy' : 'Plan default'}</dd></div>
                            <div className="so-rec__fact"><dt>Current policy</dt><dd>Audits {daysLabel(policy.snapshotRetentionDays)}, page data {daysLabel(policy.pageDataRetentionDays)}, comparisons {daysLabel(policy.comparisonRetentionDays)}</dd></div>
                            <div className="so-rec__fact"><dt>Plan limit</dt><dd>{policy.planMaxDays == null ? 'No plan limit' : daysLabel(policy.planMaxDays)}</dd></div>
                            <div className="so-rec__fact"><dt>Minimums</dt><dd>Audits {daysLabel(policy.minSnapshotDays)}, page data {daysLabel(policy.minPageDataDays)}, comparisons {daysLabel(policy.minComparisonDays)}</dd></div>
                            <div className="so-rec__fact"><dt>Automatic cleanup</dt><dd>{policy.autoCleanupEnabled ? 'On' : 'Off'}</dd></div>
                            <div className="so-rec__fact"><dt>Last updated</dt><dd><When value={policy.updatedAt} /></dd></div>
                          </dl>
                        </Card>
                      </div>
                      <div className="so-am__warn" role="note">
                        <strong>What cleanup can do</strong>
                        <ul className="mb-0">
                          <li>Historical records may be archived or deleted according to the configured policy.</li>
                          <li>Audit snapshots are immutable while they are retained.</li>
                          <li>Cleanup may remove eligible detailed page records.</li>
                          <li>Protected records, such as the latest completed audit, stay subject to system retention rules.</li>
                        </ul>
                      </div>
                      <div className="so-rec__btnrow">
                        <Button type="submit" variant="primary" disabled={busy || !dirty}>{busy && !confirming ? 'Saving…' : 'Save Retention Settings'}</Button>
                        <Button type="button" disabled={busy || !dirty} onClick={() => { setDraft(retentionDraft(policy)); setErrors({}); }}>Cancel</Button>
                      </div>
                    </form>
                    {confirming && next && (
                      <ConfirmDialog title="Save retention changes?" confirmLabel="Save changes" busyLabel="Saving…" busy={busy} error={action.error} danger onConfirm={() => void save()} onClose={() => setConfirming(false)}>
                        <p>These changes can cause eligible records to be archived or deleted the next time cleanup runs.</p>
                        <ul>
                          {next.snapshotRetentionDays < policy.snapshotRetentionDays && <li>Audit retention: {daysLabel(policy.snapshotRetentionDays)} → {daysLabel(next.snapshotRetentionDays)}</li>}
                          {next.pageDataRetentionDays < policy.pageDataRetentionDays && <li>Page data retention: {daysLabel(policy.pageDataRetentionDays)} → {daysLabel(next.pageDataRetentionDays)}</li>}
                          {next.comparisonRetentionDays < policy.comparisonRetentionDays && <li>Comparison history: {daysLabel(policy.comparisonRetentionDays)} → {daysLabel(next.comparisonRetentionDays)}</li>}
                          {!policy.autoCleanupEnabled && next.autoCleanupEnabled && <li>Automatic cleanup will be switched on.</li>}
                        </ul>
                      </ConfirmDialog>
                    )}
                  </>
                )}
              </RequestState>
            )}
          </div>
        )}
      </WebsiteGate>
      {guard.dialog}
    </div>
  );
}
