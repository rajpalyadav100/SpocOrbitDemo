import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { toErrorMessage } from '../../api/client';
import { startCrawl } from '../../api/crawlApi';
import { getCrawlSettings, updateCrawlSettings } from '../../api/crawlSettingsApi';
import { newIdempotencyKey } from '../../api/verificationApi';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { ToastRegion, showToast } from '../../components/Toast';
import type { CrawlJob } from '../../types/crawl';
import type { CrawlSettings } from '../../types/crawlSettings';
import { httpStatusOf } from '../verification/lib';
import { isAdminRole } from './auditSchedule/lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { useSelectedWebsite } from './hooks';
import { CRAWL_DISCOVERY_PATH, ONPAGE_PATH, crawlErrorMessage, crawlStatusLabel, withWebsite } from './lib';
import { useUnsavedGuard } from './recommendations/useUnsavedGuard';
import { AutoRunModulesSection } from './settings/AutoRunModulesSection';
import { CrawlScheduleSection } from './settings/CrawlScheduleSection';
import { CrawlScopeSection } from './settings/CrawlScopeSection';
import { ExecutionBehaviourSection } from './settings/ExecutionBehaviourSection';
import { NotificationsSection } from './settings/NotificationsSection';
import { SettingsSubNav } from './settings/SettingsSubNav';
import { activeJobIdOf, canEditRecipients, isDirty, isSettingsSection, scheduleDirty, toDraft, toRequest, type SettingsDraft, type SettingsSectionId } from './settings/lib';
import { ERROR_SECTION, validateSettings, type SettingsErrors } from './settings/validation';

type RunResult = { kind: 'accepted'; job: CrawlJob } | { kind: 'running'; jobId: string | null } | { kind: 'error'; message: string } | null;

/** Save failures: plan limit (402) and stale version (412) get specific text; 422 field errors arrive flattened into one message. */
function saveErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 402:
      return `Your plan does not allow these settings. ${toErrorMessage(e)}`;
    case 403:
      return 'You do not have permission to change crawl settings for this website.';
    case 409:
    case 412:
      return 'These settings were changed by someone else. Reload the page to get the latest version, then apply your changes again.';
    default:
      return toErrorMessage(e);
  }
}

/**
 * DG-ON-016-FE: On-Page SEO -> Settings. Page-local state (no Redux slice). Website and section live in the URL.
 * Settings are loaded and saved for the selected website only; the backend computes the next run and enforces plan limits and robots.txt.
 */
export function OnPageSettingsPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const readOnly = !isAdminRole(roles);
  const [params, setParams] = useSearchParams();

  const [settings, setSettings] = useState<CrawlSettings | null>(null);
  const [saved, setSaved] = useState<SettingsDraft | null>(null);
  const [draft, setDraft] = useState<SettingsDraft | null>(null);
  const [loading, setLoading] = useState(false);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [errors, setErrors] = useState<SettingsErrors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [running, setRunning] = useState(false);
  const [runResult, setRunResult] = useState<RunResult>(null);
  const seq = useRef(0);

  const apply = (s: CrawlSettings) => {
    const d = toDraft(s);
    setSettings(s);
    setSaved(d);
    setDraft(d);
  };

  const load = useCallback(() => {
    if (!websiteId) return;
    const n = ++seq.current;
    setLoading(true);
    setLoadError(null);
    setSettings(null);
    setSaved(null);
    setDraft(null);
    setErrors({});
    setFormError(null);
    setRunResult(null);
    getCrawlSettings(websiteId)
      .then((s) => {
        if (n !== seq.current) return;
        const d = toDraft(s);
        setSettings(s);
        setSaved(d);
        setDraft(d);
        setLoading(false);
      })
      .catch((e) => {
        if (n !== seq.current) return;
        setLoadError(toErrorMessage(e));
        setLoading(false);
      });
  }, [websiteId]);

  useEffect(() => {
    load();
    return () => {
      seq.current++;
    };
  }, [load]);

  const dirty = isDirty(draft, saved);
  const guard = useUnsavedGuard(dirty);

  // ---- Sub-navigation (?section=) ----
  const sectionParam = params.get('section');
  const [active, setActive] = useState<SettingsSectionId>(isSettingsSection(sectionParam) ? sectionParam : 'crawl-schedule');
  // Scroll only the shell's content area (.so-scroll). `scrollIntoView` would also scroll the overflow:hidden shell
  // and html/body, pushing the navbar off screen with no way for the user to scroll it back.
  const scrollTo = (id: SettingsSectionId) => {
    const el = document.getElementById(`so-onset-${id}`);
    const box = el?.closest<HTMLElement>('.so-scroll');
    if (!el || !box) return;
    const top = el.getBoundingClientRect().top - box.getBoundingClientRect().top + box.scrollTop - 16;
    box.scrollTo?.({ top: Math.max(0, top), behavior: 'smooth' });
  };
  const selectSection = (id: SettingsSectionId) => {
    setActive(id);
    setParams((prev) => {
      const next = new URLSearchParams(prev);
      next.set('section', id);
      return next;
    }, { replace: true });
    scrollTo(id);
  };
  // Direct link to a section: scroll once the settings are rendered.
  const ready = !!settings;
  useEffect(() => {
    if (ready && isSettingsSection(sectionParam)) scrollTo(sectionParam);
    // Only when the content first appears; later section changes scroll themselves.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [ready]);

  const patch = (p: Partial<SettingsDraft>) => {
    setDraft((d) => (d ? { ...d, ...p } : d));
    setFormError(null);
  };

  const save = async () => {
    if (!websiteId || !settings || !draft || saving) return;
    const found = validateSettings(draft, settings);
    setErrors(found);
    const keys = Object.keys(found) as Array<keyof SettingsErrors>;
    if (keys.length > 0) {
      setFormError('Please fix the highlighted fields before saving.');
      const first = ERROR_SECTION[keys[0]];
      setActive(first);
      scrollTo(first);
      return;
    }
    setSaving(true);
    setFormError(null);
    try {
      const next = await updateCrawlSettings(websiteId, settings.version, toRequest(draft, settings));
      apply(next);
      showToast('Settings saved.', 6000, 'success');
    } catch (e) {
      // Input is kept so the user can correct it.
      setFormError(saveErrorMessage(e));
    } finally {
      setSaving(false);
    }
  };

  const runNow = async () => {
    if (!websiteId || running) return;
    setRunning(true);
    setRunResult(null);
    try {
      const job = await startCrawl(websiteId, newIdempotencyKey());
      setRunResult({ kind: 'accepted', job });
    } catch (e) {
      setRunResult(httpStatusOf(e) === 409 ? { kind: 'running', jobId: activeJobIdOf(e) } : { kind: 'error', message: crawlErrorMessage(e) });
    } finally {
      setRunning(false);
    }
  };

  // No crawl-job detail route exists; Crawl & Discovery shows the current job for the website.
  const jobLink = websiteId ? withWebsite(CRAWL_DISCOVERY_PATH, websiteId) : CRAWL_DISCOVERY_PATH;
  const runResultNode = runResult && (
    runResult.kind === 'accepted' ? (
      <Alert variant="success">
        Crawl started. Job <strong>{runResult.job.id}</strong> is {crawlStatusLabel(runResult.job.status).toLowerCase()}.{' '}
        <Link to={jobLink}>View in Crawl &amp; Discovery</Link>
      </Alert>
    ) : runResult.kind === 'running' ? (
      <Alert variant="info">
        A crawl is already running for this website{runResult.jobId ? <> (job <strong>{runResult.jobId}</strong>)</> : null}.{' '}
        <Link to={jobLink}>View active crawl</Link>
      </Alert>
    ) : (
      <Alert variant="error">{runResult.message}</Alert>
    )
  );

  return (
    <div className="so-onpage so-onset">
      <OnPageHeader
        websiteId={websiteId}
        title="On-Page SEO Settings"
        description="Configure scheduled crawls and choose which SEO checks run automatically."
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Settings' },
        ]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <>
            <div className="so-onpage__toolbar">
              {/* `selectWebsite` replaces every param, so the section is carried over here. */}
              <WebsiteSelector websites={websites} value={website.id}
                onChange={(id) => guard.confirmThen(() => (isSettingsSection(sectionParam) ? setParams({ websiteId: id, section: sectionParam }) : selectWebsite(id)))} />
            </div>

            {loading && <div className="so-skeleton" role="status" aria-label="Loading settings" />}
            {loadError && (
              <Card>
                <Alert variant="error">{loadError}</Alert>
                <Button onClick={load}>Try again</Button>
              </Card>
            )}

            {settings && draft && (
              <div className="so-onset__layout">
                <aside className="so-card so-onset__aside">
                  <SettingsSubNav active={active} onSelect={selectSection} />
                </aside>

                <div className="so-onset__main">
                  {readOnly && (
                    <Alert variant="info">You can view these settings, but only organization owners and admins can change them.</Alert>
                  )}
                  {settings.isDefault && !readOnly && (
                    <Alert variant="info">No settings have been saved for this website yet. These are the default settings; save to apply them.</Alert>
                  )}
                  {formError && <Alert variant="error">{formError}</Alert>}
                  {dirty && !readOnly && <p className="so-onset__unsaved" role="status">You have unsaved changes. Select Save Settings to apply them.</p>}

                  <CrawlScheduleSection settings={settings} draft={draft} errors={errors} readOnly={readOnly}
                    pendingSchedule={!!saved && scheduleDirty(draft, saved)} onChange={patch}
                    saving={saving} running={running} canRun onSave={() => void save()} onRunNow={() => void runNow()} runResult={runResultNode} />

                  <AutoRunModulesSection modules={settings.modules} selected={draft.modules} readOnly={readOnly} error={errors.modules}
                    onChange={(modules) => patch({ modules })} />

                  <div className="so-onset__row">
                    <CrawlScopeSection scope={settings.scope} draft={draft} errors={errors} readOnly={readOnly} onChange={patch} />
                    <ExecutionBehaviourSection execution={settings.execution} planMaxPages={settings.scope.planMaxPages} draft={draft}
                      errors={errors} readOnly={readOnly} onChange={patch} />
                  </div>

                  <NotificationsSection notifications={settings.notifications} draft={draft} readOnly={readOnly}
                    emailReport={settings.emailReport} canEditRecipients={canEditRecipients(settings, !readOnly)}
                    recipientsError={errors.reportRecipients} onChange={patch} />
                </div>
              </div>
            )}
          </>
        )}
      </WebsiteGate>
      {guard.dialog}
      <ToastRegion />
    </div>
  );
}
