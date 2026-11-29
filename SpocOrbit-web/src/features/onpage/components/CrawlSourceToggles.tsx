import { CircleHelp } from '../../../components/icons';
import type { CrawlSources } from '../../../types/crawl';

interface Props {
  value: CrawlSources;
  disabled: boolean;
  onChange: (next: CrawlSources) => void;
}

const SOURCES: Array<{ key: keyof CrawlSources; label: string; info?: string }> = [
  { key: 'homepage', label: 'Homepage' },
  { key: 'sitemap', label: 'Sitemap' },
  { key: 'seedUrls', label: 'Seed URLs', info: 'Extra starting URLs saved in Crawl Configuration.' },
];

/** Homepage / Sitemap / Seed URLs selection. Defaults come from the saved configuration (set by the page). */
export function CrawlSourceToggles({ value, disabled, onChange }: Props) {
  return (
    <fieldset className="so-crawl__sources" disabled={disabled}>
      <legend className="so-onpage__label">Crawl Source</legend>
      <div className="so-crawl__sources-row">
        {SOURCES.map((s) => (
          <span key={s.key} className="so-crawl__check">
            <label className="so-crawl__check-label">
              <input type="checkbox" checked={value[s.key]} onChange={(e) => onChange({ ...value, [s.key]: e.target.checked })} />
              {s.label}
            </label>
            {s.info && (
              <span className="so-crawl__info" title={s.info}>
                <CircleHelp size={15} />
                <span className="visually-hidden">{s.info}</span>
              </span>
            )}
          </span>
        ))}
      </div>
    </fieldset>
  );
}
