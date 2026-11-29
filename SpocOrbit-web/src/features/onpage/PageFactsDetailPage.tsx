import type { ReactNode } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { getPageFacts } from '../../api/pageFactsApi';
import type { PageFactDetail } from '../../types/pageFacts';
import { isGuid } from '../problems/lib/problemSearch';
import { ONPAGE_PATH, formatDateTime, formatNumber, pagePath, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { StatusChip, Trunc } from './pageFacts/Controls';
import { useRequest } from './pageFacts/hooks';
import { JsonViewer } from './pageFacts/JsonViewer';
import { pageFactsPath, safeHttpUrl } from './pageFacts/lib';

/** Rows shown per list; the full set is in the Headings / Images / Links tabs. */
const MAX_ROWS = 50;

const text = (v: string | number | null | undefined): ReactNode =>
  v === null || v === undefined || v === '' ? <span className="so-text-muted" aria-label="Not available">—</span> : v;

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Card>
      <h3 className="so-card__title">{title}</h3>
      {children}
    </Card>
  );
}

function Facts({ rows }: { rows: Array<[string, ReactNode]> }) {
  return (
    <dl className="so-crawl__dl">
      {rows.map(([label, value]) => <div key={label}><dt>{label}</dt><dd className="so-pf__dd">{value}</dd></div>)}
    </dl>
  );
}

function Capped({ total }: { total: number }) {
  return total > MAX_ROWS ? <p className="so-text-muted so-small mb-0">Showing the first {MAX_ROWS} of {formatNumber(total)}.</p> : null;
}

function Pairs({ data, empty }: { data: Record<string, string> | null; empty: string }) {
  const entries = Object.entries(data ?? {});
  return entries.length === 0 ? <p className="so-text-muted mb-0">{empty}</p> : <Facts rows={entries.map(([k, v]): [string, ReactNode] => [k, text(v)])} />;
}

function Body({ d }: { d: PageFactDetail }) {
  const finalHref = safeHttpUrl(d.finalUrl);
  const headings = d.headings ?? [];
  const images = d.images ?? [];
  const links = d.links ?? [];
  const structured = d.structuredData ?? [];
  const hreflang = d.hreflang ?? [];
  return (
    <div className="so-pf__detail">
      {/* Safe, backend-provided message only. */}
      {(d.errorCode || d.errorMessage) && <Alert variant="error">Extraction error{d.errorCode ? ` (${d.errorCode})` : ''}: {d.errorMessage ?? 'The page could not be extracted.'}</Alert>}

      <Section title="Page">
        <Facts rows={[
          ['Page URL', text(d.url)],
          ['Final URL', finalHref ? <a href={finalHref} target="_blank" rel="noopener noreferrer">{d.finalUrl}</a> : text(d.finalUrl)],
          ['Title', text(d.title)],
          ['Meta description', text(d.metaDescription)],
          ['Canonical URL', text(d.canonicalUrl)],
          ['Robots meta', text(d.robotsMeta)],
          ['X-Robots-Tag', text(d.xRobotsTag)],
          ['Language', text(d.language)],
          ['Viewport', text(d.viewport)],
          ['Word count', d.wordCount === null ? text(null) : formatNumber(d.wordCount)],
          ['Extraction status', <StatusChip key="s" status={d.extractionStatus} />],
          ['Extraction version', text(d.extractionVersion)],
          ['Extracted at', formatDateTime(d.extractedAt)],
        ]} />
      </Section>

      <Section title={`Headings (${formatNumber(headings.length)})`}>
        {headings.length === 0 ? <p className="so-text-muted mb-0">No headings extracted.</p> : (
          <div className="so-table-scroll">
            <table className="so-table so-pf__table" aria-label="Page headings">
              <thead><tr><th scope="col">Level</th><th scope="col">Text</th><th scope="col">Position</th></tr></thead>
              <tbody>
                {headings.slice(0, MAX_ROWS).map((h, i) => <tr key={i}><td>H{h.level}</td><td><Trunc text={h.text} max={480} /></td><td>{h.order}</td></tr>)}
              </tbody>
            </table>
          </div>
        )}
        <Capped total={headings.length} />
      </Section>

      <Section title={`Images (${formatNumber(images.length)})`}>
        {images.length === 0 ? <p className="so-text-muted mb-0">No images extracted.</p> : (
          <div className="so-table-scroll">
            <table className="so-table so-pf__table" aria-label="Page images">
              <thead><tr><th scope="col">Image URL</th><th scope="col">Alt text</th><th scope="col">Dimensions</th><th scope="col">Loading</th><th scope="col">Alt status</th></tr></thead>
              <tbody>
                {images.slice(0, MAX_ROWS).map((img, i) => (
                  <tr key={i}>
                    <td><Trunc text={img.url} max={360} /></td>
                    <td>{img.altMissing ? text(null) : img.alt === '' ? <span className="so-text-muted">(empty)</span> : <Trunc text={img.alt} />}</td>
                    <td>{img.width && img.height ? `${img.width} × ${img.height}` : text(null)}</td>
                    <td>{text(img.loading)}</td>
                    <td>{img.altMissing ? <span className="so-pf__status so-pf__status--missing">⚠ Missing</span> : <span className="so-pf__status so-pf__status--present">Present</span>}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        <Capped total={images.length} />
      </Section>

      <Section title={`Links (${formatNumber(links.length)})`}>
        {links.length === 0 ? <p className="so-text-muted mb-0">No links extracted.</p> : (
          <div className="so-table-scroll">
            <table className="so-table so-pf__table" aria-label="Page links">
              <thead><tr><th scope="col">Destination URL</th><th scope="col">Anchor text</th><th scope="col">Type</th><th scope="col">Rel</th><th scope="col">NoFollow</th></tr></thead>
              <tbody>
                {links.slice(0, MAX_ROWS).map((l, i) => (
                  <tr key={i}>
                    <td><Trunc text={l.url} max={360} /></td>
                    <td><Trunc text={l.text} /></td>
                    <td>{l.type === 'internal' ? 'Internal' : 'External'}</td>
                    <td>{text(l.rel)}</td>
                    <td>{l.nofollow ? 'Yes' : 'No'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        <Capped total={links.length} />
      </Section>

      <Section title={`Structured data (${formatNumber(structured.length)})`}>
        {structured.length === 0 ? <p className="so-text-muted mb-0">No structured data extracted.</p> : structured.map((s, i) => (
          <div key={i} className="so-pf__block">
            <strong>{s.types.length > 0 ? s.types.join(', ') : 'Unknown type'}</strong> <span className="so-text-muted">{s.format}</span>
            {s.error && <Alert variant="error">Extraction error: {s.error}</Alert>}
            {s.truncated && <Alert variant="info">This block is too large to display.</Alert>}
            {s.data !== undefined && <JsonViewer value={s.data} />}
          </div>
        ))}
      </Section>

      <Section title="Open Graph"><Pairs data={d.openGraph} empty="No Open Graph tags extracted." /></Section>
      <Section title="Social metadata"><Pairs data={d.socialMetadata} empty="No social metadata extracted." /></Section>

      <Section title="Hreflang">
        {hreflang.length === 0 ? <p className="so-text-muted mb-0">No hreflang links extracted.</p> : (
          <Facts rows={hreflang.map((h): [string, ReactNode] => [h.hreflang, text(h.url)])} />
        )}
      </Section>

      <Section title="Response">
        <Facts rows={[
          ['HTTP status', text(d.statusCode)],
          ['Content type', text(d.contentType)],
        ]} />
        <h4 className="so-small mt-2">Response headers</h4>
        <Pairs data={d.responseHeaders} empty="No response headers recorded." />
      </Section>
    </div>
  );
}

/** DG-ON-003-FE: one page's extracted facts, opened from the Pages tab by crawl page id. */
export function PageFactsDetailPage() {
  const { crawlPageId } = useParams();
  const [params] = useSearchParams();
  const websiteId = params.get('websiteId') ?? undefined;
  const auditId = params.get('auditId') ?? undefined;
  const valid = !!crawlPageId && isGuid(crawlPageId) && !!auditId && isGuid(auditId) && isGuid(websiteId);

  const detail = useRequest(valid ? `${websiteId}|${auditId}|${crawlPageId}` : null, () => getPageFacts(websiteId!, auditId!, crawlPageId!));
  const back = pageFactsPath(websiteId, auditId, 'pages');
  const d = detail.data;

  return (
    <div className="so-onpage so-crawl so-pf">
      <OnPageHeader
        websiteId={websiteId}
        title="Page Facts"
        description="Extracted facts for one crawled page."
        crumbs={[
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Page Facts', to: back },
          { label: d ? pagePath(d.url) : 'Page details' },
        ]}
      />
      <p><Link to={back}>← Back to Pages</Link></p>
      {!valid && <Alert variant="error">This page link is incomplete. Return to Page Facts and open the page again.</Alert>}
      {detail.loading && !d && <div className="so-skeleton" role="status" aria-label="Loading page facts" />}
      {detail.error && <Alert variant="error">{detail.error} <Button type="button" onClick={() => detail.reload()}>Retry</Button></Alert>}
      {d && <Body d={d} />}
    </div>
  );
}
