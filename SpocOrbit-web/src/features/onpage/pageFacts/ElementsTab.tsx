import { useCallback, useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Drawer } from '../../../components/Drawer';
import { getPageFacts, listPageFactElements } from '../../../api/pageFactsApi';
import type { ElementType, PageFactElement } from '../../../types/pageFacts';
import { pagePath } from '../lib';
import { FactsPagination, ImageThumb, SearchBox, Trunc, pageNumber, type TabProps } from './Controls';
import { JsonViewer } from './JsonViewer';
import { useRequest } from './hooks';
import { PAGE_SIZE, pageDetailPath, safeHttpUrl } from './lib';

// DG-ON-003: Headings, Images, Links, Structured Data and Response tabs. One endpoint (`page-facts/elements`), selected by `type`.
// Rows are generic name/value/detail; each tab maps them to its own columns. The endpoint has no level / link-type filters.

interface PanelProps extends TabProps {
  kind: ElementType;
  noun: string;
  searchLabel: string;
  searchPlaceholder: string;
  render: (rows: PageFactElement[]) => ReactNode;
}

function ElementsPanel({ kind, websiteId, auditId, params, update, noun, searchLabel, searchPlaceholder, render }: PanelProps) {
  const page = pageNumber(params);
  const q = params.get('q') ?? '';

  const list = useRequest(
    `${kind}|${websiteId}|${auditId}|${page}|${q}`,
    () => listPageFactElements(websiteId, auditId, kind, { pageNumber: page, pageSize: PAGE_SIZE, search: q }),
    true,
  );
  const onSearch = useCallback((v: string) => update({ q: v || undefined, page: undefined }), [update]);
  const data = list.data;

  return (
    <div>
      <div className="so-pf__controls">
        <SearchBox value={q} label={searchLabel} placeholder={searchPlaceholder} onSearch={onSearch} />
        {data && data.totalCount > 0 && (
          <FactsPagination page={data.page} pageSize={data.pageSize} totalCount={data.totalCount} noun={noun} onPage={(n) => update({ page: n > 1 ? String(n) : undefined })} />
        )}
      </div>
      {list.error && (
        <Alert variant="error">
          {list.error} <Button type="button" onClick={() => list.reload()}>Retry</Button>
        </Alert>
      )}
      {list.loading && !data && <div className="so-skeleton so-pf__skeleton" role="status" aria-label={`Loading ${noun}`} />}
      {data && data.items.length === 0 && (
        <div className="so-empty">
          <div className="so-empty__title">{q ? `No ${noun} match your search` : `No ${noun} found`}</div>
          <div className="so-text-muted">{q ? 'Change the search to see more.' : `This audit has no extracted ${noun}.`}</div>
        </div>
      )}
      {data && data.items.length > 0 && <div className="so-table-scroll" aria-busy={list.loading}>{render(data.items)}</div>}
    </div>
  );
}

/** Source page of a row, linked to that page's detail view. */
function SourcePage({ row, websiteId, auditId }: { row: PageFactElement; websiteId: string; auditId: string }) {
  return <Link to={pageDetailPath(row.crawlPageId, websiteId, auditId)} title={row.pageUrl}>{pagePath(row.pageUrl)}</Link>;
}

const dash = <span className="so-text-muted" aria-label="Not available">—</span>;
const rowKey = (r: PageFactElement, i: number) => `${r.crawlPageId}-${i}`;

export function HeadingsTab(props: TabProps) {
  return (
    <ElementsPanel
      {...props} kind="headings" noun="headings" searchLabel="Search headings" searchPlaceholder="Search heading text..."
      render={(rows) => (
        <table className="so-table so-pf__table" aria-label="Extracted headings">
          <thead><tr><th scope="col">Page URL</th><th scope="col">Heading Level</th><th scope="col">Heading Text</th><th scope="col">Position</th></tr></thead>
          <tbody>
            {rows.map((r, i) => (
              <tr key={rowKey(r, i)}>
                <td><SourcePage row={r} websiteId={props.websiteId} auditId={props.auditId} /></td>
                <td>{r.name ?? dash}</td>
                <td><Trunc text={r.value} /></td>
                <td>{r.detail ?? dash}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    />
  );
}

export function ImagesTab(props: TabProps) {
  return (
    <ElementsPanel
      {...props} kind="images" noun="images" searchLabel="Search images" searchPlaceholder="Search image URL or alt text..."
      render={(rows) => (
        <table className="so-table so-pf__table" aria-label="Extracted images">
          <thead><tr><th scope="col">Image</th><th scope="col">Alt Text</th><th scope="col">Page URL</th><th scope="col">Alt Status</th></tr></thead>
          <tbody>
            {rows.map((r, i) => {
              const missing = r.detail === 'altMissing';
              return (
                <tr key={rowKey(r, i)}>
                  <td><div className="so-pf__image-cell"><ImageThumb src={safeHttpUrl(r.value)} /><Trunc text={r.value} max={200} /></div></td>
                  <td>{missing ? dash : r.name === '' ? <span className="so-text-muted">(empty)</span> : <Trunc text={r.name} />}</td>
                  <td><SourcePage row={r} websiteId={props.websiteId} auditId={props.auditId} /></td>
                  <td>
                    {missing
                      ? <span className="so-pf__status so-pf__status--missing">⚠ Missing</span>
                      : <span className="so-pf__status so-pf__status--present">Present</span>}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      )}
    />
  );
}

export function LinksTab(props: TabProps) {
  return (
    <ElementsPanel
      {...props} kind="links" noun="links" searchLabel="Search links" searchPlaceholder="Search destination URL or anchor text..."
      render={(rows) => (
        <table className="so-table so-pf__table" aria-label="Extracted links">
          <thead><tr><th scope="col">Source Page</th><th scope="col">Destination URL</th><th scope="col">Anchor Text</th><th scope="col">Link Type</th></tr></thead>
          <tbody>
            {rows.map((r, i) => {
              const href = safeHttpUrl(r.value);
              return (
                <tr key={rowKey(r, i)}>
                  <td><SourcePage row={r} websiteId={props.websiteId} auditId={props.auditId} /></td>
                  <td>{href ? <a href={href} target="_blank" rel="noopener noreferrer" title={r.value ?? undefined} className="so-pf__trunc">{r.value}</a> : <Trunc text={r.value} />}</td>
                  <td><Trunc text={r.detail} max={200} /></td>
                  <td>{r.name === 'internal' ? 'Internal' : r.name === 'external' ? 'External' : r.name ?? dash}</td>
                </tr>
              );
            })}
          </tbody>
        </table>
      )}
    />
  );
}

/** JSON-LD blocks of one page, loaded on demand (the elements endpoint carries no JSON). */
function StructuredDataDrawer({ row, websiteId, auditId, onClose }: { row: PageFactElement; websiteId: string; auditId: string; onClose: () => void }) {
  const detail = useRequest(`${websiteId}|${auditId}|${row.crawlPageId}`, () => getPageFacts(websiteId, auditId, row.crawlPageId));
  const blocks = detail.data?.structuredData ?? [];
  return (
    <Drawer title={`Structured data: ${pagePath(row.pageUrl)}`} onClose={onClose}>
      {detail.loading && <div className="so-skeleton" role="status" aria-label="Loading structured data" />}
      {detail.error && <Alert variant="error">{detail.error} <Button type="button" onClick={() => detail.reload()}>Retry</Button></Alert>}
      {detail.data && blocks.length === 0 && <p className="so-text-muted">No structured data on this page.</p>}
      {blocks.map((b, i) => (
        <div key={i} className="so-pf__block">
          <strong>{b.types.length > 0 ? b.types.join(', ') : 'Unknown type'}</strong> <span className="so-text-muted">{b.format}</span>
          {/* Extraction problems (invalid JSON-LD, too large) are shown apart from the data itself. */}
          {b.error && <Alert variant="error">Extraction error: {b.error}</Alert>}
          {b.truncated && <Alert variant="info">This block is too large to display.</Alert>}
          {b.data !== undefined && <JsonViewer value={b.data} />}
        </div>
      ))}
    </Drawer>
  );
}

export function StructuredDataTab(props: TabProps) {
  const [selected, setSelected] = useState<PageFactElement | null>(null);
  return (
    <>
      <ElementsPanel
        {...props} kind="structuredData" noun="structured data blocks" searchLabel="Search structured data" searchPlaceholder="Search schema type..."
        render={(rows) => (
          <table className="so-table so-pf__table" aria-label="Extracted structured data">
            <thead><tr><th scope="col">Page URL</th><th scope="col">Schema Type</th><th scope="col">Source Type</th><th scope="col">Validation Status</th><th scope="col">Error</th><th scope="col">Actions</th></tr></thead>
            <tbody>
              {rows.map((r, i) => (
                <tr key={rowKey(r, i)}>
                  <td><SourcePage row={r} websiteId={props.websiteId} auditId={props.auditId} /></td>
                  <td>{r.name ? <Trunc text={r.name} /> : dash}</td>
                  <td>JSON-LD</td>
                  <td>{r.value === 'valid' ? 'Valid' : r.value === 'invalid' ? 'Invalid' : r.value ?? dash}</td>
                  <td><Trunc text={r.detail} /></td>
                  <td><Button type="button" onClick={() => setSelected(r)} aria-label={`View JSON for ${pagePath(r.pageUrl)}`}>View JSON</Button></td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      />
      {selected && <StructuredDataDrawer row={selected} websiteId={props.websiteId} auditId={props.auditId} onClose={() => setSelected(null)} />}
    </>
  );
}

export function ResponseTab(props: TabProps) {
  return (
    <ElementsPanel
      {...props} kind="response" noun="response headers" searchLabel="Search response headers" searchPlaceholder="Search header name or value..."
      render={(rows) => (
        <table className="so-table so-pf__table" aria-label="Page response headers">
          <thead><tr><th scope="col">Page URL</th><th scope="col">Header</th><th scope="col">Value</th></tr></thead>
          <tbody>
            {rows.map((r, i) => (
              <tr key={rowKey(r, i)}>
                <td><SourcePage row={r} websiteId={props.websiteId} auditId={props.auditId} /></td>
                <td>{r.name ?? dash}</td>
                <td><Trunc text={r.value} max={420} /></td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    />
  );
}
