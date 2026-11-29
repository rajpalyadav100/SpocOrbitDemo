import type { ReactNode } from 'react';
import { ExternalLink, Globe, Layers, Link2, Network, type IconComponent } from '../../../components/icons';
import type { CrawlConfiguration } from '../../../types/crawl';
import { pagePath } from '../lib';
import { CrawlCard } from './CrawlCard';

interface Props {
  config: CrawlConfiguration | null;
  /** The website's URL: the homepage and the default sitemap location are derived from it. */
  websiteUrl: string;
  loading: boolean;
  error: string | null;
}

function Tile({ icon: Icon, children }: { icon: IconComponent; children: ReactNode }) {
  return (
    <>
      <span className="so-crawl__tile" aria-hidden="true"><Icon size={20} /></span>
      <span className="so-crawl__src">{children}</span>
    </>
  );
}

const isHttp = (u: string) => /^https?:\/\//i.test(u);

/** Safe external link: new tab, no opener/referrer. The full URL is in the tooltip when the text is shortened. */
function Out({ href, children }: { href: string; children: ReactNode }) {
  if (!isHttp(href)) return <span title={href}>{children}</span>;
  return (
    <a href={href} target="_blank" rel="noopener noreferrer" title={href} className="so-onpage__link so-crawl__url">
      {children}<ExternalLink size={13} aria-hidden="true" /><span className="visually-hidden"> (opens in a new tab)</span>
    </a>
  );
}

function origin(url: string): string | null {
  try {
    return new URL(url).origin;
  } catch {
    return null;
  }
}

/** Enabled sources with their locations; disabled sources are stated in text. */
export function DiscoverySourcesPanel({ config, websiteUrl, loading, error }: Props) {
  const s = config?.sources;
  const base = origin(websiteUrl);
  return (
    <CrawlCard title="Discovery Sources" icon={Layers} loading={loading} error={error}>
      {config && s && (
        <ul className="so-crawl__list">
          <li>
            <Tile icon={Globe}>
            <strong>Homepage</strong>
            {s.homepage ? <Out href={base ? `${base}/` : websiteUrl}>{base ? `${base}/` : websiteUrl}</Out> : <span className="so-text-muted">Disabled</span>}
            </Tile>
          </li>
          <li>
            <Tile icon={Network}>
            <strong>Sitemap</strong>
            {s.sitemap && base ? (
              <>
                <Out href={`${base}/sitemap.xml`}>{`${base}/sitemap.xml`}</Out>
                <span className="so-text-muted">Sitemaps declared in robots.txt are also read.</span>
              </>
            ) : <span className="so-text-muted">{s.sitemap ? 'Enabled' : 'Disabled'}</span>}
            </Tile>
          </li>
          <li>
            <Tile icon={Link2}>
            <strong>Seed URLs{s.seedUrls ? ` (${config.seedUrls.length})` : ''}</strong>
            {s.seedUrls ? (
              config.seedUrls.length > 0 ? (
                <span className="so-crawl__seeds">
                  {config.seedUrls.map((u) => <Out key={u} href={u}>{pagePath(u)}</Out>)}
                </span>
              ) : <span className="so-text-muted">None configured</span>
            ) : <span className="so-text-muted">Disabled</span>}
            </Tile>
          </li>
        </ul>
      )}
    </CrawlCard>
  );
}
