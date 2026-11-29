import { Info, Settings } from '../../../components/icons';
import type { CrawlSettingsExecution, ExecutionKey } from '../../../types/crawlSettings';
import { SettingsSwitch } from './SettingsSwitch';
import type { SettingsDraft } from './lib';
import type { SettingsErrors } from './validation';

// DG-ON-016-FE FE-06: execution toggles. Unsupported options are disabled with the backend's reason;
// retry count/delay are shown only when the contract exposes them. The crawler's safety rules always apply.

const OPTIONS: ReadonlyArray<{ key: ExecutionKey; title: string; desc: (planMaxPages: number) => string }> = [
  { key: 'skipUnchanged', title: 'Skip unchanged pages', desc: () => 'Do not re-audit pages if the content has not changed since the last crawl.' },
  { key: 'avoidOverlap', title: 'Avoid overlapping scheduled jobs', desc: () => 'Do not start a new crawl if a scheduled crawl is still running.' },
  { key: 'retryFailedPages', title: 'Retry failed pages', desc: () => 'Automatically retry failed pages with a short delay.' },
  {
    key: 'stopAtPlanLimit',
    title: 'Stop at plan page limit',
    desc: (n) => `Automatically stop the crawl when the plan page limit is reached (e.g., ${n.toLocaleString()} pages for the current plan).`,
  },
];

interface Props {
  execution: CrawlSettingsExecution;
  planMaxPages: number;
  draft: SettingsDraft;
  errors: SettingsErrors;
  readOnly: boolean;
  onChange: (patch: Partial<SettingsDraft>) => void;
}

export function ExecutionBehaviourSection({ execution, planMaxPages, draft, errors, readOnly, onChange }: Props) {
  const showAttempts = execution.retryMaxAttempts !== undefined && execution.retryMaxAttempts !== null;
  const showDelay = execution.retryDelaySeconds !== undefined && execution.retryDelaySeconds !== null;

  return (
    <section id="so-onset-advanced-settings" className="so-card so-onset__card" aria-labelledby="onset-exec-title">
      <div className="so-onset__head">
        <span className="so-onset__head-icon"><Settings size={22} /></span>
        <div className="so-onset__head-text">
          <h2 id="onset-exec-title" className="so-onset__title">Execution behaviour</h2>
          <p className="so-onset__desc">Control how the crawler runs and handles pages.</p>
        </div>
      </div>

      <ul className="so-onset__toggles">
        {OPTIONS.map((o) => {
          const unsupported = execution.unsupported?.[o.key];
          const id = `onset-exec-${o.key}`;
          return (
            <li key={o.key} className="so-onset__toggle">
              <SettingsSwitch checked={!unsupported && draft[o.key]} disabled={readOnly || !!unsupported}
                labelledBy={`${id}-label`} describedBy={`${id}-desc`} onChange={(v) => onChange({ [o.key]: v } as Partial<SettingsDraft>)} />
              <div>
                <span id={`${id}-label`} className="so-onset__row-title">{o.title}</span>
                <span id={`${id}-desc`} className="so-onset__row-desc">
                  {unsupported ? `Not available: ${unsupported}` : o.desc(planMaxPages)}
                </span>
                {o.key === 'retryFailedPages' && draft.retryFailedPages && !unsupported && (showAttempts || showDelay) && (
                  <div className="so-onset__retry">
                    {showAttempts && (
                      <div className="so-onset__field">
                        <label htmlFor="onset-retryMaxAttempts" className="so-onset__label">Retry attempts</label>
                        <input id="onset-retryMaxAttempts" type="number" min={1} inputMode="numeric"
                          className={`so-field so-onset__control so-onset__control--num${errors.retryMaxAttempts ? ' so-field--error' : ''}`}
                          value={draft.retryMaxAttempts} disabled={readOnly} aria-invalid={errors.retryMaxAttempts ? true : undefined}
                          aria-describedby={errors.retryMaxAttempts ? 'onset-retryMaxAttempts-error' : undefined}
                          onChange={(e) => onChange({ retryMaxAttempts: e.target.value })} />
                        {errors.retryMaxAttempts && <div id="onset-retryMaxAttempts-error" className="so-field-error">{errors.retryMaxAttempts}</div>}
                      </div>
                    )}
                    {showDelay && (
                      <div className="so-onset__field">
                        <label htmlFor="onset-retryDelaySeconds" className="so-onset__label">Delay (seconds)</label>
                        <input id="onset-retryDelaySeconds" type="number" min={0} inputMode="numeric"
                          className={`so-field so-onset__control so-onset__control--num${errors.retryDelaySeconds ? ' so-field--error' : ''}`}
                          value={draft.retryDelaySeconds} disabled={readOnly} aria-invalid={errors.retryDelaySeconds ? true : undefined}
                          aria-describedby={errors.retryDelaySeconds ? 'onset-retryDelaySeconds-error' : undefined}
                          onChange={(e) => onChange({ retryDelaySeconds: e.target.value })} />
                        {errors.retryDelaySeconds && <div id="onset-retryDelaySeconds-error" className="so-field-error">{errors.retryDelaySeconds}</div>}
                      </div>
                    )}
                  </div>
                )}
              </div>
            </li>
          );
        })}
      </ul>

      <p className="so-onset__note">
        <Info size={18} />
        Note: The plan page limit is enforced by the backend on every crawl. These options never bypass the crawler&apos;s safety rules or robots.txt.
      </p>
    </section>
  );
}
