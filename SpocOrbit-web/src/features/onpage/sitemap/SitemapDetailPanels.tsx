import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Download, ExternalLink, ListChecks, RefreshCw, Wrench } from '../../../components/icons';
import { getSitemapSource } from '../../../api/sitemapApi';
import type { SmSitemap, SmSitemapDetail } from '../../../types/sitemap';
import { formatDateTimeLong, formatNumber } from '../lib';
import { Facts, dash } from '../contentQuality/IssueDetailPanels';
import { safeHttpUrl } from '../pageFacts/lib';
import { sitemapDetailPath, sourceFileName, stateLabel } from './lib';
import { useRequest } from '../pageFacts/hooks';
import { saveBlob } from '../metadata/lib';
import { ExternalUrl, StateChip } from './SitemapTabs';

// FE-ON-008: the Sitemap Detail tabs and Quick Actions. Everything shown is backend data; what the backend does not provide is said so plainly.

/** robots.txt of the sitemap's host, offered only when robots.txt is how the sitemap was discovered. */
export function robotsTxtUrl(d: SmSitemapDetail): string | null {
  if (d.discoverySource !== 'RobotsTxt') return null;
  try {
    return safeHttpUrl(new URL('/robots.txt', d.sitemapUrl).toString());
  } catch {
    return null;
  }
}

const NotProvided = ({ title, text }: { title: string; text: string }) => (
  <div className="so-empty"><div className="so-empty__title">{title}</div><div className="so-text-muted">{text}</div></div>
);

/** The file-level validation result. Rule-by-rule findings (with evidence and corrections) are the Issues tab. */
export function ValidationTab({ d }: { d: SmSitemapDetail }) {
  return (
    <div>
      <Facts
        rows={[
          ['Validation result', <StateChip key="v" value={d.validationStatus} />],
          ['Processing status', stateLabel(d.processingStatus)],
          ['HTTP status', d.httpStatusCode == null ? dash(null) : d.httpStatusCode],
          ['Content type', dash(d.contentType)],
          ['Valid / Warnings / Errors', `${formatNumber(d.validUrls)} / ${formatNumber(d.warningCount)} / ${formatNumber(d.errorCount)}`],
          ['Validation message', d.errorMessage ? d.errorMessage : <span key="m" className="so-text-muted">No file-level error was reported.</span>],
        ]}
      />
      <p className="so-text-muted so-small mt-3 mb-0">Rule codes, evidence and recommended corrections for individual URLs are listed on the Issues tab of the Sitemaps dashboard.</p>
    </div>
  );
}

/**
 * Design gap 7: the sitemap XML as downloaded during the audit, with a Download button. React renders the text as text (never as markup); a
 * file longer than the server's limit is shown and downloaded cut, and says so.
 */
export function SourceTab({ websiteId, auditId, d }: { websiteId: string; auditId: string; d: SmSitemapDetail }) {
  const source = useRequest(`${websiteId}|${auditId}|${d.id}`, (signal) => getSitemapSource(websiteId, auditId, d.id, signal));
  if (source.loading && !source.data) return <div className="so-skeleton" role="status" aria-label="Loading the sitemap source" />;
  if (source.error) return <NotProvided title="Source XML could not be loaded" text={source.error} />;
  const s = source.data;
  if (!s || !s.available || s.content == null) {
    return <NotProvided title="Source XML is not available" text={s?.unavailableReason ?? 'No source was stored for this sitemap.'} />;
  }
  const download = () => saveBlob(new Blob([s.content!], { type: 'application/xml;charset=utf-8' }), sourceFileName(s.sitemapUrl, s.truncated));
  return (
    <div>
      <div className="so-sm__source-bar">
        <span className="so-text-muted so-small">
          {formatNumber(s.storedChars ?? s.content.length)} characters{s.fileSizeBytes != null ? ` of a ${formatNumber(s.fileSizeBytes)}-byte file` : ''}
        </span>
        <Button type="button" onClick={download}><Download size={16} />Download{s.truncated ? ' (partial)' : ''}</Button>
      </div>
      {s.truncated && (
        <p className="so-text-muted so-small">The file is longer than the stored limit, so only its beginning is shown and downloaded. The full file is at the sitemap URL.</p>
      )}
      <pre className="so-sm__source" aria-label={`Source of ${s.sitemapUrl}`} tabIndex={0}><code>{s.content}</code></pre>
    </div>
  );
}

export const HistoryTab = () => (
  <NotProvided title="History is not available" text="The backend keeps only the latest validation of each audit, so earlier runs of this sitemap are not listed." />
);

interface DiscoveryProps {
  d: SmSitemapDetail;
  websiteId: string;
  auditId: string;
  /** All sitemaps of the audit, to find the nested ones. */
  all: SmSitemap[];
}

export function DiscoveryTab({ d, websiteId, auditId, all }: DiscoveryProps) {
  const robots = robotsTxtUrl(d);
  const nested = all.filter((s) => s.parentSitemapId?.toLowerCase() === d.id.toLowerCase());
  const parent: ReactNode = d.parentSitemapUrl
    ? (d.parentSitemapId ? <Link key="p" to={sitemapDetailPath(d.parentSitemapId, websiteId, auditId)}>{d.parentSitemapUrl}</Link> : <ExternalUrl key="p" url={d.parentSitemapUrl} />)
    : <span key="p" className="so-text-muted">None (top-level sitemap)</span>;
  return (
    <div>
      <Facts
        rows={[
          ['Discovery source', d.discoverySource ? stateLabel(d.discoverySource) : dash(null)],
          ['robots.txt reference', robots ? <a key="r" href={robots} target="_blank" rel="noopener noreferrer">{robots}</a> : <span key="r" className="so-text-muted">Not referenced in robots.txt</span>],
          ['Parent sitemap', parent],
          ['Discovery timestamp', d.discoveredAt ? formatDateTimeLong(d.discoveredAt) : dash(null)],
        ]}
      />
      <h4 className="so-small so-li__section mt-3">Nested sitemap references</h4>
      {nested.length === 0 ? (
        <p className="so-text-muted mb-0">This sitemap lists no nested sitemaps.</p>
      ) : (
        <ul aria-label="Nested sitemaps">
          {nested.map((n) => <li key={n.id}><Link to={sitemapDetailPath(n.id, websiteId, auditId)}>{n.sitemapUrl}</Link></li>)}
        </ul>
      )}
    </div>
  );
}

interface QuickProps {
  detail: SmSitemapDetail;
  /** The user's role allows revalidation and Fix Center tasks. */
  canWrite: boolean;
  busy: boolean;
  onRevalidate: () => void;
  /** Fix Center page with this website and audit as context. */
  fixTo: string;
}

/**
 * The backend validates a whole audit, so Revalidate Sitemap re-runs the audit's validation. It has no sitemap download endpoint, so Download Sitemap is
 * not offered. View in robots.txt appears only when robots.txt is the discovery source.
 */
export function SitemapQuickActions({ detail, canWrite, busy, onRevalidate, fixTo }: QuickProps) {
  const robots = robotsTxtUrl(detail);
  return (
    <Card>
      <h3 className="so-card__title"><Wrench size={18} /> Quick Actions</h3>
      {!canWrite && <p className="so-text-muted so-small">You do not have permission to revalidate this sitemap.</p>}
      <div className="so-md__quick">
        {canWrite && <Button variant="primary" disabled={busy} onClick={onRevalidate} title="Re-runs the validation of all sitemaps in this audit"><RefreshCw size={16} />{busy ? 'Working…' : 'Revalidate Sitemap'}</Button>}
        {robots && <a href={robots} target="_blank" rel="noopener noreferrer" className="btn so-btn"><ExternalLink size={16} /> View in robots.txt<span className="visually-hidden"> (opens in a new tab)</span></a>}
        {canWrite && <Link to={fixTo} className="btn so-btn" title="Opens Fix Center"><ListChecks size={16} /> Create Fix Task</Link>}
      </div>
      {canWrite && <p className="so-text-muted so-small mt-2 mb-0">Revalidate re-runs the validation of every sitemap in this audit. Sitemap download is not available.</p>}
    </Card>
  );
}
