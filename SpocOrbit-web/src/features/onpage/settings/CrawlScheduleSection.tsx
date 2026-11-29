import type { ReactNode } from 'react';
import { Button } from '../../../components/Button';
import { Calendar, Clock, Globe, Play, Save } from '../../../components/icons';
import type { CrawlSettings, SettingsDayOfWeek, SettingsFrequency } from '../../../types/crawlSettings';
import { WEBSITE_TIMEZONE } from '../../../types/crawlSettings';
import { SettingsSwitch } from './SettingsSwitch';
import { DAYS, DAYS_OF_MONTH, TIME_SLOTS, formatNextRun, timezoneLabel, type SettingsDraft } from './lib';
import type { SettingsErrors } from './validation';

// DG-ON-016-FE FE-03: Automatic Crawling card. Next run is the backend's `nextRunAt`; it is never computed here.

interface Props {
  settings: CrawlSettings;
  draft: SettingsDraft;
  errors: SettingsErrors;
  readOnly: boolean;
  /** Schedule fields differ from the saved values, so the shown next run is the saved one. */
  pendingSchedule: boolean;
  onChange: (patch: Partial<SettingsDraft>) => void;
  saving: boolean;
  running: boolean;
  canRun: boolean;
  onSave: () => void;
  onRunNow: () => void;
  runResult: ReactNode;
}

function ErrorText({ id, error }: { id: string; error?: string }) {
  return error ? <div id={`${id}-error`} className="so-field-error">{error}</div> : null;
}

export function CrawlScheduleSection({ settings, draft, errors, readOnly, pendingSchedule, onChange, saving, running, canRun, onSave, onRunNow, runResult }: Props) {
  const fieldsDisabled = readOnly || !draft.enabled;
  const timezones = [WEBSITE_TIMEZONE, ...settings.schedule.supportedTimezones.filter((t) => t !== WEBSITE_TIMEZONE)];
  const invalid = (k: keyof SettingsErrors) => (errors[k] ? { 'aria-invalid': true as const, 'aria-describedby': `onset-${k}-error` } : {});

  return (
    <section id="so-onset-crawl-schedule" className="so-card so-onset__card" aria-labelledby="onset-schedule-title">
      {/* Design: heading row spans the card (toggle top-right); below it fields | divider | next run + actions. */}
      <div className="so-onset__head so-onset__head--schedule">
        <span className="so-onset__head-icon"><Calendar size={22} /></span>
        <div className="so-onset__head-text">
          <h2 id="onset-schedule-title" className="so-onset__title">
            Automatic Crawling
            <span className={`so-onset__state so-onset__state--${draft.enabled ? 'on' : 'off'}`}>{draft.enabled ? 'Enabled' : 'Disabled'}</span>
          </h2>
          <p className="so-onset__desc">Automatically crawl your website on a schedule and run the selected SEO checks.</p>
        </div>
        <div className="so-onset__head-toggle">
          <SettingsSwitch id="onset-enabled" checked={draft.enabled} disabled={readOnly} labelledBy="onset-enabled-label" onChange={(enabled) => onChange({ enabled })} />
          <span id="onset-enabled-label" className="so-onset__toggle-label">Enable automatic crawling</span>
        </div>
      </div>

      <div className="so-onset__schedule">
        <div className="so-onset__schedule-main">
          <div className="so-onset__fields">
            <div className="so-onset__field">
              <label htmlFor="onset-frequency" className="so-onset__label">Frequency</label>
              <select id="onset-frequency" className={`so-field so-onset__control${errors.frequency ? ' so-field--error' : ''}`} value={draft.frequency}
                disabled={fieldsDisabled} {...invalid('frequency')}
                onChange={(e) => onChange({ frequency: e.target.value as SettingsFrequency })}>
                {settings.schedule.supportedFrequencies.map((f) => <option key={f} value={f}>{f}</option>)}
              </select>
              <ErrorText id="onset-frequency" error={errors.frequency} />
            </div>
            {draft.frequency === 'Weekly' && (
              <div className="so-onset__field">
                <label htmlFor="onset-dayOfWeek" className="so-onset__label">Day of week</label>
                <select id="onset-dayOfWeek" className={`so-field so-onset__control${errors.dayOfWeek ? ' so-field--error' : ''}`} value={draft.dayOfWeek}
                  disabled={fieldsDisabled} {...invalid('dayOfWeek')}
                  onChange={(e) => onChange({ dayOfWeek: e.target.value as SettingsDayOfWeek | '' })}>
                  <option value="">Select a day</option>
                  {DAYS.map((d) => <option key={d} value={d}>{d}</option>)}
                </select>
                <ErrorText id="onset-dayOfWeek" error={errors.dayOfWeek} />
              </div>
            )}
            {draft.frequency === 'Monthly' && (
              <div className="so-onset__field">
                {/* GAP-30: days 29-31 are not offered so the crawl runs every month. */}
                <label htmlFor="onset-dayOfMonth" className="so-onset__label">Day of month</label>
                <select id="onset-dayOfMonth" className={`so-field so-onset__control${errors.dayOfMonth ? ' so-field--error' : ''}`} value={draft.dayOfMonth}
                  disabled={fieldsDisabled} {...invalid('dayOfMonth')}
                  onChange={(e) => onChange({ dayOfMonth: e.target.value })}>
                  <option value="">Select a day</option>
                  {DAYS_OF_MONTH.map((d) => <option key={d} value={String(d)}>{d}</option>)}
                </select>
                <ErrorText id="onset-dayOfMonth" error={errors.dayOfMonth} />
              </div>
            )}
            <div className="so-onset__field">
              <label htmlFor="onset-timeOfDay" className="so-onset__label">Time</label>
              <div className="so-onset__iconfield">
                <Clock size={16} />
                <select id="onset-timeOfDay" className={`so-field so-onset__control${errors.timeOfDay ? ' so-field--error' : ''}`} value={draft.timeOfDay}
                  disabled={fieldsDisabled} {...invalid('timeOfDay')} onChange={(e) => onChange({ timeOfDay: e.target.value })}>
                  {!TIME_SLOTS.some((t) => t.value === draft.timeOfDay) && <option value={draft.timeOfDay}>{draft.timeOfDay || 'Select a time'}</option>}
                  {TIME_SLOTS.map((t) => <option key={t.value} value={t.value}>{t.label}</option>)}
                </select>
              </div>
              <ErrorText id="onset-timeOfDay" error={errors.timeOfDay} />
            </div>
            <div className="so-onset__field so-onset__field--wide">
              <label htmlFor="onset-timezone" className="so-onset__label">Timezone</label>
              <div className="so-onset__iconfield">
                <Globe size={16} />
                <select id="onset-timezone" className={`so-field so-onset__control${errors.timezone ? ' so-field--error' : ''}`} value={draft.timezone}
                  disabled={fieldsDisabled} {...invalid('timezone')} onChange={(e) => onChange({ timezone: e.target.value })}>
                  {timezones.map((t) => <option key={t} value={t}>{timezoneLabel(t)}</option>)}
                </select>
              </div>
              <ErrorText id="onset-timezone" error={errors.timezone} />
            </div>
          </div>
          {!draft.enabled && <p className="so-onset__hint">Automatic crawling is off. Your schedule is kept and you can still run a crawl manually.</p>}
        </div>

        <div className="so-onset__schedule-side">
          <div className="so-onset__nextrun">
            <span className="so-onset__nextrun-label"><Calendar size={18} />Next scheduled run</span>
            <span className="so-onset__nextrun-value" data-testid="next-run">
              {settings.schedule.enabled ? formatNextRun(settings.schedule.nextRunAt) : 'Not scheduled'}
            </span>
            {pendingSchedule && <span className="so-onset__hint">Save settings to update the next run.</span>}
          </div>
          <div className="so-onset__actions">
            {canRun && (
              <Button className="so-onset__btn so-onset__btn--outline" onClick={onRunNow} disabled={running}>
                <Play size={16} />{running ? 'Starting…' : 'Run Crawl Now'}
              </Button>
            )}
            {!readOnly && (
              <Button variant="primary" className="so-onset__btn so-onset__btn--primary" onClick={onSave} disabled={saving}>
                <Save size={16} />{saving ? 'Saving…' : 'Save Settings'}
              </Button>
            )}
          </div>
          <div aria-live="polite">{runResult}</div>
        </div>
      </div>
    </section>
  );
}
