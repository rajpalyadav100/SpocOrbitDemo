import { CircleCheck, Info, Link2, Target } from '../../../components/icons';
import type { CrawlSettingsScope } from '../../../types/crawlSettings';
import { SettingsSwitch } from './SettingsSwitch';
import { SOURCE_LABEL, type SettingsDraft } from './lib';
import type { SettingsErrors } from './validation';

// DG-ON-016-FE FE-05: crawl source and limits. The page limit comes from the backend entitlement (`planMaxPages`);
// robots.txt is always respected (product safety policy), so its switch is shown locked on.

interface Props {
  scope: CrawlSettingsScope;
  draft: SettingsDraft;
  errors: SettingsErrors;
  readOnly: boolean;
  onChange: (patch: Partial<SettingsDraft>) => void;
}

function InfoHint({ text }: { text: string }) {
  return (
    <span className="so-onset__info" title={text}>
      <Info size={14} />
      <span className="visually-hidden">{text}</span>
    </span>
  );
}

const err = (id: string, e?: string) => (e ? <div id={`${id}-error`} className="so-field-error">{e}</div> : null);
const aria = (id: string, e?: string, hint?: string) => ({
  'aria-invalid': e ? (true as const) : undefined,
  'aria-describedby': e ? `${id}-error` : hint,
});

export function CrawlScopeSection({ scope, draft, errors, readOnly, onChange }: Props) {
  const depthOptions = Array.from({ length: Math.max(1, scope.maxDepthLimit) }, (_, i) => i + 1);
  const planText = `Plan limit: ${scope.planMaxPages.toLocaleString()} pages per website`;

  return (
    <section id="so-onset-crawl-scope" className="so-card so-onset__card" aria-labelledby="onset-scope-title">
      <div className="so-onset__head">
        <span className="so-onset__head-icon"><Target size={22} /></span>
        <div className="so-onset__head-text">
          <h2 id="onset-scope-title" className="so-onset__title">Crawl Scope</h2>
          <p className="so-onset__desc">Define what to crawl and how many pages to include in each crawl.</p>
        </div>
      </div>

      <fieldset className="so-onset__fieldset" aria-describedby={errors.source ? 'onset-source-error' : undefined}>
        <legend className="so-onset__label">Crawl source</legend>
        <div className="so-onset__radios">
          {scope.sources.map((o) => {
            const id = `onset-source-${o.code}`;
            const unavailable = !o.available || (o.code === 'DiscoveredUrls' && scope.discoveredUrlCount === 0);
            return (
              <label key={o.code} htmlFor={id} className={`so-onset__radio${draft.source === o.code ? ' so-onset__radio--checked' : ''}${unavailable ? ' so-onset__radio--disabled' : ''}`}
                title={unavailable ? (o.reason ?? 'No discovered URLs yet.') : undefined}>
                <input id={id} type="radio" name="onset-source" value={o.code} checked={draft.source === o.code}
                  disabled={readOnly || unavailable} onChange={() => onChange({ source: o.code })} />
                {SOURCE_LABEL[o.code]}
              </label>
            );
          })}
        </div>
        {err('onset-source', errors.source)}
      </fieldset>

      <div className="so-onset__grid2">
        <div className="so-onset__field">
          {draft.source === 'Sitemap' ? (
            <>
              <label htmlFor="onset-sitemapUrl" className="so-onset__label">Sitemap URL <span className="so-onset__req" aria-hidden="true">*</span></label>
              <div className="so-onset__iconfield">
                <Link2 size={16} />
                <input id="onset-sitemapUrl" type="url" className={`so-field so-onset__control${errors.sitemapUrl ? ' so-field--error' : ''}`}
                  value={draft.sitemapUrl} placeholder="https://www.example.com/sitemap.xml" disabled={readOnly} required
                  {...aria('onset-sitemapUrl', errors.sitemapUrl)} onChange={(e) => onChange({ sitemapUrl: e.target.value })} />
              </div>
              {err('onset-sitemapUrl', errors.sitemapUrl)}
            </>
          ) : draft.source === 'DiscoveredUrls' ? (
            <>
              <span className="so-onset__label">Discovered URLs</span>
              <p className="so-onset__readonly" id="onset-discovered">
                {scope.discoveredUrlCount.toLocaleString()} URLs found by previous crawls will be re-crawled.
              </p>
            </>
          ) : (
            <>
              <label htmlFor="onset-websiteUrl" className="so-onset__label">Website URL <span className="so-onset__req" aria-hidden="true">*</span></label>
              <div className="so-onset__iconfield">
                <Link2 size={16} />
                <input id="onset-websiteUrl" type="url" className="so-field so-onset__control" value={scope.websiteUrl} readOnly
                  aria-describedby="onset-websiteUrl-hint" />
              </div>
              <div id="onset-websiteUrl-hint" className="so-onset__hint">Change the website URL on the Websites page.</div>
            </>
          )}
        </div>

        <div className="so-onset__field">
          <label htmlFor="onset-maxPages" className="so-onset__label">
            Maximum pages per crawl <InfoHint text="The backend enforces your plan's page allowance on every crawl." />
          </label>
          <div className="so-onset__pages">
            <input id="onset-maxPages" type="number" inputMode="numeric" min={1} max={scope.planMaxPages}
              className={`so-field so-onset__control so-onset__control--num${errors.maxPages ? ' so-field--error' : ''}`}
              value={draft.maxPages} disabled={readOnly} {...aria('onset-maxPages', errors.maxPages, 'onset-maxPages-hint')}
              onChange={(e) => onChange({ maxPages: e.target.value })} />
            <span className="so-onset__planchip">{planText}</span>
          </div>
          {errors.maxPages ? err('onset-maxPages', errors.maxPages) : (
            <div id="onset-maxPages-hint" className="so-onset__hint">
              This limit comes from your active subscription plan{scope.planName ? ` (${scope.planName})` : ''}.
            </div>
          )}
        </div>
      </div>

      <div className="so-onset__grid3">
        <div className="so-onset__field">
          <label htmlFor="onset-maxDepth" className="so-onset__label">
            Crawl depth <InfoHint text="How many links away from the start page the crawler follows." />
          </label>
          <select id="onset-maxDepth" className={`so-field so-onset__control${errors.maxDepth ? ' so-field--error' : ''}`} value={draft.maxDepth}
            disabled={readOnly} {...aria('onset-maxDepth', errors.maxDepth)} onChange={(e) => onChange({ maxDepth: e.target.value })}>
            {!depthOptions.some((n) => String(n) === draft.maxDepth) && <option value={draft.maxDepth}>{draft.maxDepth}</option>}
            {depthOptions.map((n) => <option key={n} value={String(n)}>Up to {n} {n === 1 ? 'level' : 'levels'}</option>)}
          </select>
          {err('onset-maxDepth', errors.maxDepth)}
        </div>
        <div className="so-onset__field">
          <label htmlFor="onset-includePatterns" className="so-onset__label">
            Include URL patterns (optional) <InfoHint text="Only URLs matching these paths are crawled. Separate patterns with commas; * is a wildcard." />
          </label>
          <input id="onset-includePatterns" type="text" className={`so-field so-onset__control${errors.includePatterns ? ' so-field--error' : ''}`}
            value={draft.includePatterns} placeholder="e.g. /blog/*, /docs/*" disabled={readOnly}
            {...aria('onset-includePatterns', errors.includePatterns)} onChange={(e) => onChange({ includePatterns: e.target.value })} />
          {err('onset-includePatterns', errors.includePatterns)}
        </div>
        <div className="so-onset__field">
          <label htmlFor="onset-excludePatterns" className="so-onset__label">
            Exclude URL patterns (optional) <InfoHint text="URLs matching these paths are skipped. Separate patterns with commas; * is a wildcard." />
          </label>
          <input id="onset-excludePatterns" type="text" className={`so-field so-onset__control${errors.excludePatterns ? ' so-field--error' : ''}`}
            value={draft.excludePatterns} placeholder="e.g. /admin/*, /login/*" disabled={readOnly}
            {...aria('onset-excludePatterns', errors.excludePatterns)} onChange={(e) => onChange({ excludePatterns: e.target.value })} />
          {err('onset-excludePatterns', errors.excludePatterns)}
        </div>
      </div>

      <div className="so-onset__robots">
        <span className="so-onset__robots-icon"><CircleCheck size={20} /></span>
        <div className="so-onset__robots-text">
          <span id="onset-robots-label" className="so-onset__row-title">Respect robots.txt</span>
          <span id="onset-robots-desc" className="so-onset__row-desc">Honor the website&apos;s robots.txt rules during crawling. Always enforced by SpocOrbit.</span>
        </div>
        <SettingsSwitch checked disabled labelledBy="onset-robots-label" describedBy="onset-robots-desc" onChange={() => undefined} />
      </div>
    </section>
  );
}
