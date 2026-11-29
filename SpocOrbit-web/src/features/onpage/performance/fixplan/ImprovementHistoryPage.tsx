import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Alert } from '../../../../components/Alert';
import { Button } from '../../../../components/Button';
import { Card } from '../../../../components/Card';
import { Dialog } from '../../../../components/Dialog';
import { listPageImprovementHistory } from '../../../../api/performanceFixApi';
import type { ImprovementEvent } from '../../../../types/performanceFix';
import { ONPAGE_PATH, formatDateTimeLong, withWebsite } from '../../lib';
import { FactsPagination, FilterSelect } from '../../pageFacts/Controls';
import { useRequest } from '../../pageFacts/hooks';
import { PerfEmpty, PerfSkeleton } from '../PerfBits';
import { dateOf, perfPageNumber, performanceDetailPath, performancePath } from '../lib';
import { BackLink } from './FixPlanBits';
import { FixPlanShell, type FixPlanContext } from './FixPlanShell';
import { EVENT_TYPES, EVENT_TYPE_LABEL, FIX_PAGE_SIZE, comparisonPath, fixPlanPath, isEventType } from './lib';

// FE-ON-012-F2.9: the improvement timeline of ONE page, from the first audit to the latest comparison. Every record belongs to the page in the URL;
// filters (event type, status, dates) and paging live in the URL.

export function ImprovementHistoryPage() {
  const { pageId = '' } = useParams();
  return (
    <FixPlanShell
      title="Improvement History"
      description="Everything that happened to this page's performance, from audit to fix to re-audit."
      crumbs={(websiteId, auditId) => [
        { label: 'Monitoring' },
        { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
        { label: 'Page Performance', to: websiteId ? performancePath(websiteId, auditId) : undefined },
        { label: 'Improvement History' },
      ]}
    >
      {(ctx) => <Body pageId={pageId} {...ctx} />}
    </FixPlanShell>
  );
}

function Details({ event, pageId, websiteId, auditId, onClose }: { event: ImprovementEvent; pageId: string; websiteId: string; auditId?: string; onClose: () => void }) {
  return (
    <Dialog title={event.title} onClose={onClose}>
      <dl className="so-rec__facts">
        <div className="so-rec__fact"><dt>Event</dt><dd>{EVENT_TYPE_LABEL[event.type]}</dd></div>
        <div className="so-rec__fact"><dt>Date</dt><dd>{formatDateTimeLong(event.at)}</dd></div>
        <div className="so-rec__fact"><dt>Status</dt><dd>{event.status ?? '—'}</dd></div>
      </dl>
      <p className="so-rec__text">{event.summary ?? <span className="so-pp__na">No further details were recorded.</span>}</p>
      <div className="so-rec__btnrow">
        {event.planId && <Link to={fixPlanPath(event.planId, websiteId, auditId)} className="btn so-btn">Open fix plan</Link>}
        {event.comparisonId && <Link to={comparisonPath(pageId, websiteId, auditId, { comparisonId: event.comparisonId })} className="btn so-btn">Open comparison</Link>}
        <Button type="button" onClick={onClose}>Close</Button>
      </div>
    </Dialog>
  );
}

function Body({ pageId, websiteId, auditId, params, update }: { pageId: string } & FixPlanContext) {
  const rawType = params.get('type');
  const eventType = isEventType(rawType) ? rawType : undefined;
  const status = params.get('status') ?? undefined;
  const from = dateOf(params.get('from'));
  const to = dateOf(params.get('to'));
  const page = perfPageNumber(params);
  const invalidRange = !!from && !!to && from > to;
  const req = useRequest(invalidRange ? null : `fpimp|${websiteId}|${pageId}|${params.toString()}`, (signal) =>
    listPageImprovementHistory(websiteId, pageId, { eventType, status, from, to, pageNumber: page, pageSize: FIX_PAGE_SIZE }, signal), true);
  const d = req.data;
  const [openId, setOpenId] = useState<string | null>(null);
  const open = d?.items.find((e) => e.id === openId);
  const filtered = !!(eventType || status || from || to);

  return (
    <>
      <div className="so-onpage__toolbar">
        <BackLink to={performanceDetailPath(pageId, websiteId, auditId, 'history')}>Back to Page</BackLink>
        <Link to={comparisonPath(pageId, websiteId, auditId)} className="btn so-btn so-onpage__btn">Compare Performance</Link>
      </div>
      <Card>
        <div className="so-pp__filters">
          <FilterSelect label="Event type" value={eventType ?? ''} options={[{ value: '', label: 'All' }, ...EVENT_TYPES.map((t) => ({ value: t, label: EVENT_TYPE_LABEL[t] }))]} onChange={(v) => update({ type: v || undefined, page: undefined })} />
          <FilterSelect label="Status" value={status ?? ''} options={[{ value: '', label: 'All' }, ...(d?.statuses ?? []).map((s) => ({ value: s, label: s }))]} onChange={(v) => update({ status: v || undefined, page: undefined })} />
          <label className="so-pf__filter"><span>From:</span><input type="date" value={from ?? ''} max={to} onChange={(e) => update({ from: e.target.value || undefined, page: undefined })} /></label>
          <label className="so-pf__filter"><span>To:</span><input type="date" value={to ?? ''} min={from} onChange={(e) => update({ to: e.target.value || undefined, page: undefined })} /></label>
          {filtered && <Button type="button" onClick={() => update({ type: undefined, status: undefined, from: undefined, to: undefined, page: undefined })}>Clear filters</Button>}
        </div>
        {invalidRange && <Alert variant="error">The start date must be on or before the end date.</Alert>}
        {req.error && <Alert variant="error">{req.error} <Button type="button" onClick={() => req.reload()}>Retry</Button></Alert>}
        {req.loading && !d && <PerfSkeleton label="Loading improvement history" />}
        {d && d.items.length === 0 && <PerfEmpty title="No improvement history">{filtered ? 'No events match these filters.' : 'Events appear here after the first audit of this page.'}</PerfEmpty>}
        {d && d.items.length > 0 && (
          <>
            <ol className="so-fp__timeline" aria-label="Page improvement timeline">
              {d.items.map((e) => (
                <li key={e.id} className={`so-fp__tl-item${e.type === 'Improvement' ? ' so-fp__tl-item--up' : e.type === 'Regression' ? ' so-fp__tl-item--down' : ''}`}>
                  <time dateTime={e.at}>{formatDateTimeLong(e.at)}</time>
                  <div>
                    <strong>{e.type === 'Improvement' ? '▲ ' : e.type === 'Regression' ? '▼ ' : ''}{e.title}</strong>
                    <span className="so-text-muted so-small"> · {EVENT_TYPE_LABEL[e.type]}{e.status ? ` · ${e.status}` : ''}</span>
                    {e.summary && <div className="so-small">{e.summary}</div>}
                    <Button type="button" onClick={() => setOpenId(e.id)} aria-label={`View details: ${e.title}`}>View Details</Button>
                  </div>
                </li>
              ))}
            </ol>
            <FactsPagination page={page} pageSize={d.pageSize} totalCount={d.totalCount} noun="events" onPage={(n) => update({ page: n === 1 ? undefined : String(n) })} />
          </>
        )}
      </Card>
      {open && <Details event={open} pageId={pageId} websiteId={websiteId} auditId={auditId} onClose={() => setOpenId(null)} />}
    </>
  );
}
