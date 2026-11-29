import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { CircleX, Eye, Info, TriangleAlert } from '../../../components/icons';
import { listSitemapIssues } from '../../../api/sitemapApi';
import { formatNumber } from '../lib';
import { Clip } from '../metadata/MdTable';
import { pageWindow, severityClass } from '../metadata/lib';
import { useRequest } from '../pageFacts/hooks';
import { ActionMenu } from './ActionMenu';
import { issueDetailPath } from './lib';

// FE-ON-008: "Top Sitemap Issues" card under the dashboard tabs (as in the design). It pages on its own state, so it does not share the tab table's
// query values; "Issues" tab is the filtered view of the same data.

const SIZES = [5, 10, 25] as const;
const SEV_ICON = { Error: CircleX, Warning: TriangleAlert, Info } as const;

interface Props {
  websiteId: string;
  auditId: string;
  /** Total issues shown in the title (the summary's count). */
  total: number;
  /** Bumped after a new run so the list reloads from the backend. */
  version: string;
  /** The dashboard query string, so Back from a detail page restores the tab. */
  from: string;
}

export function TopIssues({ websiteId, auditId, total, version, from }: Props) {
  const [page, setPage] = useState(1);
  const [size, setSize] = useState<number>(SIZES[0]);
  const list = useRequest(`${websiteId}|${auditId}|${version}|${page}|${size}`, (signal) => listSitemapIssues(websiteId, auditId, { pageNumber: page, pageSize: size }, signal), true);
  const data = list.data;
  const last = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1;

  return (
    <Card className="so-sm__top">
      <h3 className="so-card__title">Top Sitemap Issues ({formatNumber(total)})</h3>
      {list.error && <Alert variant="error">{list.error} <Button type="button" onClick={() => list.reload()}>Retry</Button></Alert>}
      {list.loading && !data && <div className="so-skeleton so-pf__skeleton" role="status" aria-label="Loading top sitemap issues" />}
      {data && data.items.length === 0 && <div className="so-empty"><div className="so-empty__title">No sitemap issues found</div></div>}
      {data && data.items.length > 0 && (
        <>
          <div className="so-table-scroll" aria-busy={list.loading}>
            <table className="so-table so-pf__table so-md__table" aria-label="Top sitemap issues">
              <thead>
                <tr>{['#', 'Rule Code', 'Issue', 'Severity', 'Affected URLs', 'Example / Evidence', 'Actions'].map((h) => <th key={h} scope="col">{h}</th>)}</tr>
              </thead>
              <tbody>
                {data.items.map((r, i) => {
                  const to = issueDetailPath(r.id, websiteId, auditId, from);
                  const Icon = SEV_ICON[r.severity];
                  return (
                    <tr key={r.id}>
                      <td>{(page - 1) * data.pageSize + i + 1}</td>
                      <td><Link to={to}>{r.ruleCode}</Link></td>
                      <td>{r.ruleName}</td>
                      <td><span className={severityClass(r.severity)}><Icon size={13} /> {r.severity}</span></td>
                      <td>{formatNumber(r.affectedUrls)}</td>
                      <td><Clip text={r.sampleEvidence} /></td>
                      <td>
                        <span className="so-pf__actions">
                          <Link to={to} className="so-pf__icon-link" aria-label={`View top issue ${r.ruleCode} details`} title="View detail"><Eye size={16} /></Link>
                          <ActionMenu label={`top issue ${r.ruleCode}`} items={[{ label: 'View detail', to }]} />
                        </span>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
          <nav className="so-md__pager" aria-label="Top sitemap issues pagination">
            <p className="mb-0" role="status" aria-live="polite">Showing {(page - 1) * data.pageSize + 1}–{Math.min(page * data.pageSize, data.totalCount)} of {formatNumber(data.totalCount)} issues</p>
            <label className="so-md__size">
              <span>Rows per page:</span>
              <select value={size} onChange={(e) => { setSize(Number(e.target.value)); setPage(1); }}>
                {SIZES.map((s) => <option key={s} value={s}>{s}</option>)}
              </select>
            </label>
            <div className="so-md__pages">
              <button type="button" className="so-pf__pager-btn" disabled={page <= 1} onClick={() => setPage(page - 1)} aria-label="Previous top issues page"><span aria-hidden="true">‹</span></button>
              {pageWindow(page, last).map((n, i) => (n === '…'
                ? <span key={`gap-${i}`} aria-hidden="true">…</span>
                : <button key={n} type="button" className={`so-pf__pager-btn${n === page ? ' so-md__page--current' : ''}`} aria-current={n === page ? 'page' : undefined} aria-label={`Top issues page ${n}`} onClick={() => setPage(n)}>{n}</button>))}
              <button type="button" className="so-pf__pager-btn" disabled={page >= last} onClick={() => setPage(page + 1)} aria-label="Next top issues page"><span aria-hidden="true">›</span></button>
            </div>
          </nav>
        </>
      )}
    </Card>
  );
}
