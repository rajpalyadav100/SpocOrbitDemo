import { Bell } from '../../../components/icons';
import type { CrawlNotificationEvent, CrawlSettingsEmailReport, CrawlSettingsNotifications } from '../../../types/crawlSettings';
import { EmailReportSettings } from './EmailReportSettings';
import { SettingsSwitch } from './SettingsSwitch';
import type { SettingsDraft } from './lib';

// DG-ON-016-FE FE-07: only events the notification service supports are shown (`supported` from the backend).
// Uses the existing `.so-toggle-row` notification row layout.
// DG-ON-017-FE: the "Email crawl report" subsection is rendered below these rows when the backend returns `emailReport`.

const EVENTS: ReadonlyArray<{ event: CrawlNotificationEvent; key: 'crawlCompleted' | 'crawlFailed' | 'planLimitReached'; title: string; desc: string }> = [
  { event: 'CrawlCompleted', key: 'crawlCompleted', title: 'Crawl completed', desc: 'Notify me when a scheduled or manual crawl finishes.' },
  { event: 'CrawlFailed', key: 'crawlFailed', title: 'Crawl failed', desc: 'Notify me when a crawl fails or is stopped by an error.' },
  { event: 'PlanLimitReached', key: 'planLimitReached', title: 'Plan page limit reached', desc: 'Notify me when a crawl stops because the plan page limit was reached.' },
];

interface Props {
  notifications: CrawlSettingsNotifications | null;
  draft: SettingsDraft;
  readOnly: boolean;
  emailReport: CrawlSettingsEmailReport | null;
  canEditRecipients: boolean;
  recipientsError?: string;
  onChange: (patch: Partial<SettingsDraft>) => void;
}

export function NotificationsSection({ notifications, draft, readOnly, emailReport, canEditRecipients, recipientsError, onChange }: Props) {
  const shown = EVENTS.filter((e) => notifications?.supported.includes(e.event));

  return (
    <section id="so-onset-notifications" className="so-card so-onset__card" aria-labelledby="onset-notify-title">
      <div className="so-onset__head">
        <span className="so-onset__head-icon"><Bell size={22} /></span>
        <div className="so-onset__head-text">
          <h2 id="onset-notify-title" className="so-onset__title">Notifications</h2>
          <p className="so-onset__desc">Choose which crawl events send you a notification.</p>
        </div>
      </div>

      {shown.length === 0 ? (
        <div className="so-empty">
          <div className="so-empty__title">No notification preferences available</div>
          <div className="so-text-muted">Crawl notifications are not available for this website yet.</div>
        </div>
      ) : (
        <ul className="so-onset__notify">
          {shown.map((e) => (
            <li key={e.event} className="so-toggle-row">
              <div>
                <div id={`onset-notify-${e.key}-label`} className="so-toggle-row__label">{e.title}</div>
                <div id={`onset-notify-${e.key}-desc`} className="so-text-muted">{e.desc}</div>
              </div>
              <SettingsSwitch checked={draft[e.key]} disabled={readOnly} labelledBy={`onset-notify-${e.key}-label`}
                describedBy={`onset-notify-${e.key}-desc`} onChange={(v) => onChange({ [e.key]: v } as Partial<SettingsDraft>)} />
            </li>
          ))}
        </ul>
      )}

      {emailReport && (
        <EmailReportSettings emailReport={emailReport} draft={draft} readOnly={readOnly} canEditRecipients={canEditRecipients}
          error={recipientsError} onChange={onChange} />
      )}
    </section>
  );
}
