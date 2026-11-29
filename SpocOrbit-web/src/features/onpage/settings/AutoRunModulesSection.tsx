import { useEffect, useRef } from 'react';
import { Info, Layers } from '../../../components/icons';
import type { CrawlSettingsModule } from '../../../types/crawlSettings';
import { isSelectable, moduleIcon } from './lib';

// DG-ON-016-FE FE-04: modules come from the backend registry only. Availability and plan restrictions are never decided here.
// Supporting pages (Overview, Crawl & Discovery, Page Facts, Reports, Website Changes) are not in the registry, so they never appear.

interface Props {
  modules: CrawlSettingsModule[];
  selected: string[];
  readOnly: boolean;
  error?: string;
  onChange: (selected: string[]) => void;
}

export function AutoRunModulesSection({ modules, selected, readOnly, error, onChange }: Props) {
  // Audit Monitoring (and anything else) is only shown when the registry marks it executable.
  const shown = modules.filter((m) => m.executable);
  const selectable = shown.filter(isSelectable).map((m) => m.code);
  const chosen = selectable.filter((c) => selected.includes(c));
  const all = selectable.length > 0 && chosen.length === selectable.length;
  const some = chosen.length > 0 && !all;
  const allRef = useRef<HTMLInputElement>(null);
  useEffect(() => {
    if (allRef.current) allRef.current.indeterminate = some;
  }, [some]);

  const toggle = (code: string, on: boolean) => onChange(on ? [...selected, code] : selected.filter((c) => c !== code));

  return (
    <section id="so-onset-auto-run-modules" className="so-card so-onset__card" aria-labelledby="onset-modules-title">
      <div className="so-onset__head">
        <span className="so-onset__head-icon"><Layers size={22} /></span>
        <div className="so-onset__head-text">
          <h2 id="onset-modules-title" className="so-onset__title">Choose modules to run automatically</h2>
          <p className="so-onset__desc">Select the SEO audit modules that should run during each scheduled crawl.</p>
        </div>
        {selectable.length > 0 && (
          <label className="so-onset__selectall">
            <input ref={allRef} type="checkbox" checked={all} disabled={readOnly}
              aria-label={all ? 'Clear all modules' : 'Select all modules'}
              onChange={() => onChange(all ? [] : selectable)} />
            {all ? 'Clear all' : 'Select all'}
          </label>
        )}
      </div>

      {shown.length === 0 ? (
        <div className="so-empty">
          <div className="so-empty__title">No audit modules available</div>
          <div className="so-text-muted">The audit module registry returned no executable modules for this website.</div>
        </div>
      ) : (
        <ul className="so-onset__modules" aria-describedby={error ? 'onset-modules-error' : undefined}>
          {shown.map((m) => {
            const Icon = moduleIcon(m.code);
            const enabled = isSelectable(m);
            const id = `onset-module-${m.code}`;
            return (
              <li key={m.code} className={`so-onset__module${enabled ? '' : ' so-onset__module--disabled'}`}>
                <input id={id} type="checkbox" checked={enabled && selected.includes(m.code)} disabled={readOnly || !enabled}
                  aria-describedby={`${id}-desc`} onChange={(e) => toggle(m.code, e.target.checked)} />
                <span className="so-onset__module-icon"><Icon size={22} /></span>
                <label htmlFor={id} className="so-onset__module-text">
                  <span className="so-onset__module-title">
                    {m.label}
                    {!enabled && <span className="so-onset__chip">{m.available ? 'Unavailable' : 'Plan'}</span>}
                  </span>
                  <span id={`${id}-desc`} className="so-onset__module-desc">
                    {m.description}
                    {!enabled && m.unavailableReason && <span className="so-onset__module-reason"> {m.unavailableReason}</span>}
                  </span>
                </label>
              </li>
            );
          })}
        </ul>
      )}
      {error && <div id="onset-modules-error" className="so-field-error">{error}</div>}

      <p className="so-onset__note">
        <Info size={18} />
        Note: Overview, Crawl &amp; Discovery, Page Facts, Reports and Website Changes are supporting pages / data views and are not independent audit checks, so they are not configurable here.
      </p>
    </section>
  );
}
