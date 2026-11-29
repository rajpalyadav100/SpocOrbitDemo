import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { getAiUsage, listAiUsageHistory } from '../../../api/recommendationsApi';
import { formatDateTime, formatNumber, pagePath } from '../lib';
import type { TabProps } from '../pageFacts/Controls';
import { useRequest } from '../pageFacts/hooks';
import { AiUsageSummary } from './AiUsageSummary';
import { PAGE_SIZES, pageOf, recLabel, sizeOf } from './lib';

// FE-ON-011.7: AI usage and limits. Credits, breakdown and history are the server's; a missing value reads "Unavailable", never 0.

const dash = <span className="so-text-muted" aria-label="Not available">Unavailable</span>;
const ISO_DATE = /^\d{4}-\d{2}-\d{2}$/;

export function AiUsageTab({ websiteId, params, update }: Pick<TabProps, 'websiteId' | 'params' | 'update'>) {
  const usage = useRequest(`usage|${websiteId}`, (signal) => getAiUsage(websiteId, signal));
  const page = pageOf(params);
  const size = sizeOf(params);
  const dateFrom = ISO_DATE.test(params.get('from') ?? '') ? params.get('from')! : undefined;
  const dateTo = ISO_DATE.test(params.get('to') ?? '') ? params.get('to')! : undefined;
  const history = useRequest(
    `usage-history|${websiteId}|${page}|${size}|${dateFrom ?? ''}|${dateTo ?? ''}`,
    (signal) => listAiUsageHistory(websiteId, { pageNumber: page, pageSize: size, dateFrom, dateTo }, signal),
    true,
  );
  const u = usage.data;
  const h = history.data;
  const last = h ? Math.max(1, Math.ceil(h.totalCount / h.pageSize)) : 1;
  const max = Math.max(0, ...(u?.byFeature ?? []).map((f) => f.credits));

  return (
    <>
      {usage.loading && !u && <div className="so-skeleton" role="status" aria-label="Loading AI usage" />}
      {usage.error && <Alert variant="error">{usage.error} <Button type="button" onClick={() => usage.reload()}>Retry</Button></Alert>}
      {u && (
        <div className="so-sm__charts">
          <AiUsageSummary usage={u} title="Usage summary" />
          <Card>
            <h3 className="so-card__title">Remaining credits</h3>
            <p className="so-rec__usage-line mb-1"><strong>{formatNumber(u.remaining)}</strong> credits remaining</p>
            {u.remaining <= 0 && <Alert variant="error">No AI credits are available. Generation is blocked until credits reset{u.canUpgrade ? ' or you upgrade your plan' : ''}.</Alert>}
            {u.canUpgrade && <Link to="/settings/billing" className="btn so-btn so-btn-primary">Upgrade Plan</Link>}
          </Card>
        </div>
      )}

      {u && (
        <Card>
          <h3 className="so-card__title">Usage by feature (this month)</h3>
          {u.byFeature.length === 0 ? <p className="so-text-muted mb-0">Unavailable: no feature breakdown was returned.</p> : (
            <ul className="so-km__bars" aria-label="AI usage by feature">
              {u.byFeature.map((f) => (
                <li key={f.feature}>
                  <span className="so-km__bar-label">{recLabel(f.feature)}</span>
                  <span className="so-km__bar-track" aria-hidden="true"><span className="so-km__bar" style={{ width: `${max > 0 ? (f.credits / max) * 100 : 0}%` }} /></span>
                  <span className="so-km__bar-value">{formatNumber(f.credits)} ({Math.round(f.percent)}%)</span>
                </li>
              ))}
            </ul>
          )}
        </Card>
      )}

      <Card>
        <h3 className="so-card__title">Usage history</h3>
        <div className="so-pf__controls">
          <label className="so-pf__filter"><span>From:</span><input type="date" value={dateFrom ?? ''} onChange={(e) => update({ from: e.target.value || undefined, page: undefined })} /></label>
          <label className="so-pf__filter"><span>To:</span><input type="date" value={dateTo ?? ''} onChange={(e) => update({ to: e.target.value || undefined, page: undefined })} /></label>
        </div>
        {history.loading && !h && <div className="so-skeleton so-pf__skeleton" role="status" aria-label="Loading usage history" />}
        {history.error && <Alert variant="error">{history.error} <Button type="button" onClick={() => history.reload()}>Retry</Button></Alert>}
        {h && h.items.length === 0 && <div className="so-empty"><div className="so-empty__title">No AI usage history</div><div className="so-text-muted">Generated suggestions will be listed here.</div></div>}
        {h && h.items.length > 0 && (
          <>
            <div className="so-table-scroll" aria-busy={history.loading}>
              <table className="so-table" aria-label="AI usage history">
                <thead><tr><th scope="col">Date</th><th scope="col">Feature</th><th scope="col">Credits</th><th scope="col">Page URL</th><th scope="col">Status</th></tr></thead>
                <tbody>
                  {h.items.map((r) => (
                    <tr key={r.id}>
                      <td>{formatDateTime(r.date)}</td>
                      <td>{recLabel(r.feature)}</td>
                      <td>{formatNumber(r.credits)}</td>
                      <td>{r.pageUrl ? <span title={r.pageUrl}>{pagePath(r.pageUrl)}</span> : dash}</td>
                      <td>{r.status ?? dash}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <nav className="so-md__pager" aria-label="AI usage history pagination">
              <p className="mb-0" role="status" aria-live="polite">Showing {((page - 1) * h.pageSize + 1).toLocaleString()}–{Math.min(page * h.pageSize, h.totalCount).toLocaleString()} of {formatNumber(h.totalCount)}</p>
              <label className="so-md__size">
                <span>Rows per page:</span>
                <select value={size} onChange={(e) => update({ size: Number(e.target.value) === PAGE_SIZES[0] ? undefined : e.target.value, page: undefined })}>
                  {PAGE_SIZES.map((s) => <option key={s} value={s}>{s}</option>)}
                </select>
              </label>
              <div className="so-md__pages">
                <button type="button" className="so-pf__pager-btn" disabled={page <= 1} onClick={() => update({ page: page - 1 > 1 ? String(page - 1) : undefined })} aria-label="Previous page"><span aria-hidden="true">‹</span></button>
                <span aria-current="page">Page {page} of {last}</span>
                <button type="button" className="so-pf__pager-btn" disabled={page >= last} onClick={() => update({ page: String(page + 1) })} aria-label="Next page"><span aria-hidden="true">›</span></button>
              </div>
            </nav>
          </>
        )}
      </Card>
    </>
  );
}
