import { useState } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Mail } from '../../../components/icons';
import { PaidFeatureNotice } from '../../../components/PaidFeatureNotice';
import { PAID_FEATURE, usePlanFeature } from '../../billing/usePlanFeature';
import type { CrawlReportEvent, CrawlReportEventKey, CrawlSettingsEmailReport } from '../../../types/crawlSettings';
import { SettingsSwitch } from './SettingsSwitch';
import type { SettingsDraft } from './lib';
import { recipientError } from './validation';

// DG-ON-017-FE: "Email crawl report" subsection of Settings -> Notifications.
// Events and recipients come from the backend (draft contract, DG-ON-017-FE-NOTES.md); nothing is defaulted here.

const EVENTS: ReadonlyArray<{ event: CrawlReportEvent; key: CrawlReportEventKey; title: string; desc: string }> = [
  { event: 'ScheduledCompleted', key: 'scheduledCompleted', title: 'After a scheduled crawl', desc: 'Email the report when a scheduled crawl completes.' },
  { event: 'ManualCompleted', key: 'manualCompleted', title: 'After a manual crawl', desc: 'Email the report when a crawl started with Run Crawl Now completes.' },
  { event: 'PartiallyCompleted', key: 'partiallyCompleted', title: 'Crawl partially completed', desc: 'Email the report when some pages or audit modules did not finish.' },
  { event: 'Failed', key: 'failed', title: 'Crawl failed', desc: 'Email a short failure report when a crawl fails.' },
  { event: 'PageLimitReached', key: 'pageLimitReached', title: 'Plan page limit reached', desc: 'Email the report when a crawl stops because the plan page limit was reached.' },
];

/** Informational only: describes the email, never shows crawl figures. */
const REPORT_CONTENTS = [
  'Website and crawl status',
  'Completion date and time',
  'Pages discovered, fetched, failed and skipped',
  'SEO score and issue severity summary, when available',
  'Audit module execution summary',
  'A View Crawl Report link',
];

interface Props {
  emailReport: CrawlSettingsEmailReport;
  draft: SettingsDraft;
  /** Preferences are read-only (not an owner/admin). */
  readOnly: boolean;
  /** Recipients can be added/removed (backend permission and owner/admin). */
  canEditRecipients: boolean;
  error?: string;
  onChange: (patch: Partial<SettingsDraft>) => void;
}

export function EmailReportSettings({ emailReport, draft, readOnly, canEditRecipients, error, onChange }: Props) {
  const [email, setEmail] = useState('');
  const [addError, setAddError] = useState<string | null>(null);
  const [announce, setAnnounce] = useState('');

  const shown = EVENTS.filter((e) => emailReport.supportedEvents.includes(e.event));
  // PLAN-FREE-001: report emails use a paid email provider; treated like unavailable email (choices kept, controls disabled).
  const planLocked = usePlanFeature(PAID_FEATURE.email).locked;
  const unavailable = !emailReport.emailAvailable || planLocked;
  const eventsDisabled = readOnly || unavailable;
  const editable = canEditRecipients && !unavailable;
  const recipients = draft.reportRecipients;
  const allOff = shown.length > 0 && shown.every((e) => !draft.reportEvents[e.key]);
  const shownError = addError ?? error;

  const setEvent = (key: CrawlReportEventKey, value: boolean) => onChange({ reportEvents: { ...draft.reportEvents, [key]: value } });

  const add = () => {
    const found = recipientError(email, recipients, emailReport.maxRecipients);
    if (found) {
      setAddError(found);
      return;
    }
    const v = email.trim();
    onChange({ reportRecipients: [...recipients, v] });
    setEmail('');
    setAddError(null);
    setAnnounce(`${v} added to report recipients.`);
  };

  const remove = (r: string) => {
    onChange({ reportRecipients: recipients.filter((x) => x !== r) });
    setAnnounce(`${r} removed from report recipients.`);
  };

  const nameOf = (r: string) => emailReport.recipients.find((x) => x.email.toLowerCase() === r.toLowerCase())?.name ?? null;

  return (
    <div className="so-onset__report" role="group" aria-labelledby="onset-report-title">
      <div className="so-onset__report-head">
        <span className="so-onset__report-icon" aria-hidden="true"><Mail size={18} /></span>
        <div>
          <h3 id="onset-report-title" className="so-onset__subtitle">Email crawl report</h3>
          <p className="so-onset__desc">Email a crawl report to the recipients below when a crawl reaches one of the selected outcomes.</p>
        </div>
      </div>

      {planLocked && <PaidFeatureNotice compact title="Crawl report emails" />}
      {!planLocked && unavailable && (
        <Alert variant="info">
          Email reports are not available right now.{emailReport.unavailableReason ? ` ${emailReport.unavailableReason}` : ''} Your saved choices are kept.
        </Alert>
      )}

      {shown.length === 0 ? (
        <p className="so-onset__hint">No crawl report events are available for this website yet.</p>
      ) : (
        <ul className="so-onset__notify" aria-label="Email report events">
          {shown.map((e) => (
            <li key={e.event} className="so-toggle-row">
              <div>
                <div id={`onset-report-${e.key}-label`} className="so-toggle-row__label">{e.title}</div>
                <div id={`onset-report-${e.key}-desc`} className="so-text-muted">{e.desc}</div>
              </div>
              <SettingsSwitch checked={draft.reportEvents[e.key]} disabled={eventsDisabled} labelledBy={`onset-report-${e.key}-label`}
                describedBy={`onset-report-${e.key}-desc`} onChange={(v) => setEvent(e.key, v)} />
            </li>
          ))}
        </ul>
      )}
      {allOff && !unavailable && (
        <p className="so-onset__hint" data-testid="report-off">Email reports are turned off. No crawl report emails will be sent.</p>
      )}

      <div className="so-onset__report-recipients">
        <h4 id="onset-report-recipients-title" className="so-onset__label">Report recipients</h4>

        {!emailReport.recipientsVisible ? (
          <p className="so-onset__hint">Report recipients are managed by your organization owners and admins.</p>
        ) : (
          <>
            {editable && (
              <div className="so-onset__report-add">
                <div className="so-onset__field">
                  <label htmlFor="onset-report-recipient" className="so-onset__label">Add recipient email</label>
                  <div className="so-onset__iconfield">
                    <Mail size={16} />
                    <input id="onset-report-recipient" type="email" autoComplete="off" placeholder="name@company.com"
                      className={`so-field so-onset__control${shownError ? ' so-field--error' : ''}`} value={email}
                      aria-invalid={shownError ? true : undefined}
                      aria-describedby={shownError ? 'onset-report-recipient-error' : 'onset-report-recipient-hint'}
                      onChange={(e) => { setEmail(e.target.value); setAddError(null); }}
                      onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); add(); } }} />
                  </div>
                  {shownError ? (
                    <div id="onset-report-recipient-error" className="so-field-error">{shownError}</div>
                  ) : (
                    <span id="onset-report-recipient-hint" className="so-onset__hint">
                      Only members of your organization can receive reports. Up to {emailReport.maxRecipients} recipients.
                    </span>
                  )}
                </div>
                <Button type="button" onClick={add}>Add recipient</Button>
              </div>
            )}

            {recipients.length === 0 ? (
              <div className="so-empty">
                <div className="so-empty__title">No recipients configured</div>
                <div className="so-text-muted">
                  No one will receive crawl report emails{editable ? ' until you add a recipient.' : '. Ask an organization owner or admin to add recipients.'}
                </div>
              </div>
            ) : (
              <>
                <ul className="so-chips so-onset__report-list" aria-label="Report recipients">
                  {recipients.map((r) => {
                    const name = nameOf(r);
                    return (
                      <li key={r} className="so-chip">
                        <span className="so-chip__text">{name ? `${name} (${r})` : r}</span>
                        {editable && (
                          <button type="button" className="so-chip__remove" aria-label={`Remove ${r}`} onClick={() => remove(r)}>×</button>
                        )}
                      </li>
                    );
                  })}
                </ul>
                <p className="so-onset__hint" data-testid="report-recipient-summary">
                  {recipients.length === 1 ? '1 recipient' : `${recipients.length} recipients`} will receive crawl reports. Organization members are not added automatically.
                </p>
              </>
            )}
            {!editable && !readOnly && emailReport.emailAvailable && !emailReport.canManageRecipients && (
              <p className="so-onset__hint">Recipients can't be changed here for this website.</p>
            )}
          </>
        )}
        <div className="visually-hidden" aria-live="polite">{announce}</div>
      </div>

      <div className="so-onset__report-preview" role="group" aria-labelledby="onset-report-preview-title">
        <h4 id="onset-report-preview-title" className="so-onset__label">What the report includes</h4>
        <ul>
          {REPORT_CONTENTS.map((c) => <li key={c}>{c}</li>)}
        </ul>
        <p className="so-onset__hint">Each email contains results from the crawl that just finished. No figures are shown here.</p>
      </div>
    </div>
  );
}
