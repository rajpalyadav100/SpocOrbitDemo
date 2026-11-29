import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Card } from '../../../components/Card';
import { Eye } from '../../../components/icons';
import { listSnapshotIssues, listSnapshotPages, listSnapshotRecommendations } from '../../../api/auditMonitoringApi';
import type { AmListParams, AmPagedParams, AmSnapshotDetail, AmSnapshotIssue, AmSnapshotPage, AmSnapshotRecommendation } from '../../../types/auditMonitoring';
import { RECOMMENDATIONS_PATH, formatDateTime, formatDateTimeLong, formatNumber, pagePath } from '../lib';
import { Chip, Clip, MdTable, UrlCell } from '../metadata/MdTable';
import { LifecycleBadge, Kpi, Score } from './Bits';
import { durationText, lifecycleDetailPath, oneOf, reviewStatusLabel, severityOptions, SEVERITIES } from './lib';

// FE-ON-013-F1.3: the five snapshot tabs. Only the mounted tab loads data. Everything here reads the selected historical snapshot,
// never the current crawl state.

type Update = (patch: Record<string, string | undefined>) => void;
interface TabProps {
  websiteId: string;
  detail: AmSnapshotDetail;
  params: URLSearchParams;
  update: Update;
}

const SCORE_ROWS: ReadonlyArray<{ key: 'technical' | 'content' | 'accessibility' | 'performance'; label: string }> = [
  { key: 'technical', label: 'Technical' }, { key: 'content', label: 'Content' }, { key: 'accessibility', label: 'Accessibility' }, { key: 'performance', label: 'Performance' },
];

const text = (v: unknown): string => (typeof v === 'string' || typeof v === 'number' || typeof v === 'boolean' ? String(v) : JSON.stringify(v));

export function SummaryTab({ detail: d }: Pick<TabProps, 'detail'>) {
  const a = d.audit;
  const summary = d.summary ? Object.entries(d.summary).filter(([, v]) => v != null) : [];
  return (
    <div className="so-am__stack">
      {d.dataState !== 'Available' && <Alert variant="info">This snapshot has {d.dataState === 'Partial' ? 'partial' : 'unavailable'} historical data. Some values may be incomplete.</Alert>}
      <div className="so-am__metrics so-am__metrics--4">
        <Kpi label="Overall Score" value={<Score value={d.scores.overall} />} />
        {/* FE-CRAWL-LIMIT-001: "Total Pages" showed pagesDiscovered; labelled for what it is. Both figures are this audit's own. */}
        <Kpi label="Pages Discovered" value={d.execution?.pagesDiscovered == null ? <span className="so-am__na">Unavailable</span> : formatNumber(d.execution.pagesDiscovered)} />
        <Kpi label="Pages Fetched" value={d.execution?.pageLimit != null ? `${formatNumber(a.pagesScanned)} / ${formatNumber(d.execution.pageLimit)}` : formatNumber(a.pagesScanned)} />
        <Kpi label="Total Issues" value={formatNumber(a.totalIssues)} />
        <Kpi label="New Issues" value={formatNumber(a.newIssues)} />
        <Kpi label="Resolved Issues" value={formatNumber(a.resolvedIssues)} />
        <Kpi label="Persistent Issues" value={formatNumber(a.persistentIssues)} />
        <Kpi label="Regressed Issues" value={formatNumber(a.regressedIssues)} />
      </div>
      <div className="so-pp__two">
        <Card>
          <h3 className="so-card__title">Category scores</h3>
          <div className="so-table-scroll">
            <table className="so-table" aria-label="Category score breakdown">
              <thead><tr><th scope="col">Category</th><th scope="col">Score</th></tr></thead>
              <tbody>{SCORE_ROWS.map((r) => <tr key={r.key}><td>{r.label}</td><td><Score value={d.scores[r.key]} /></td></tr>)}</tbody>
            </table>
          </div>
        </Card>
        <Card>
          <h3 className="so-card__title">Issues by severity</h3>
          <div className="so-table-scroll">
            <table className="so-table" aria-label="Issues by severity">
              <thead><tr><th scope="col">Severity</th><th scope="col">Issues</th></tr></thead>
              <tbody>{SEVERITIES.map((s) => <tr key={s}><td>{s}</td><td>{formatNumber(d.severity[s.toLowerCase() as 'high'])}</td></tr>)}</tbody>
            </table>
          </div>
        </Card>
      </div>
      <div className="so-pp__two">
        <Card>
          <h3 className="so-card__title">Issues by category</h3>
          {d.categories.length === 0 ? <div className="so-text-muted">No category breakdown was recorded for this audit.</div> : (
            <div className="so-table-scroll">
              <table className="so-table" aria-label="Issues by category">
                <thead><tr><th scope="col">Category</th><th scope="col">Issues</th></tr></thead>
                <tbody>{d.categories.map((c) => <tr key={c.category}><td>{c.category}</td><td>{formatNumber(c.count)}</td></tr>)}</tbody>
              </table>
            </div>
          )}
        </Card>
        <Card>
          <h3 className="so-card__title">Audit summary</h3>
          {summary.length === 0 ? <p className="mb-0 so-text-muted">No summary was recorded for this audit.</p> : (
            <dl className="so-am__facts so-am__facts--compact">{summary.map(([k, v]) => <div key={k}><dt>{k}</dt><dd>{text(v)}</dd></div>)}</dl>
          )}
        </Card>
      </div>
    </div>
  );
}

/** The snapshot issues endpoint filters by severity, category and search only, and returns no lifecycle or review state per row. */
export function IssuesTab({ websiteId, detail, params, update }: TabProps) {
  const snapshotId = detail.audit.snapshotId;
  const categories = detail.categories.map((c) => ({ value: c.category, label: c.category }));
  return (
    <MdTable<AmSnapshotIssue, AmListParams>
      name="Snapshot issues" noun="issues" scope={`${websiteId}|${snapshotId}`} params={params} update={update}
      searchLabel="Search issues" searchPlaceholder="Search by rule code or description..." emptyTitle="No issues" emptyText="No issues were captured for this snapshot."
      listFilters={{ search: params.get('q')?.trim() || undefined, severity: oneOf(params.get('severity'), SEVERITIES), category: oneOf(params.get('category'), categories.map((c) => c.value)) }}
      filters={[{ param: 'severity', label: 'Severity', options: severityOptions }, { param: 'category', label: 'Category', options: categories }]}
      rowKey={(r) => r.findingId}
      load={(p, signal) => listSnapshotIssues(websiteId, snapshotId, p, signal)}
      columns={[
        { header: 'Rule Code', cell: (r) => r.ruleCode },
        { header: 'Issue', cell: (r) => <Clip text={r.description} max={280} /> },
        { header: 'Page URL', cell: (r) => (r.pageUrl ? <UrlCell url={r.pageUrl} path={pagePath(r.pageUrl)} /> : <span className="so-am__na">—</span>) },
        { header: 'Category', cell: (r) => r.category ?? '—' },
        { header: 'Severity', cell: (r) => <Chip value={r.severity} /> },
        { header: 'Actions', cell: (r) => <Link to={lifecycleDetailPath(r.findingId, websiteId, snapshotId)} className="so-pf__icon-link" aria-label={`View issue ${r.ruleCode} history`}><Eye size={16} /></Link> },
      ]}
    />
  );
}

export function RecommendationsTab({ websiteId, detail, params, update }: TabProps) {
  const snapshotId = detail.audit.snapshotId;
  return (
    <MdTable<AmSnapshotRecommendation, AmPagedParams>
      name="Snapshot recommendations" noun="recommendations" scope={`${websiteId}|${snapshotId}`} params={params} update={update} noSearch
      searchLabel="" searchPlaceholder="" emptyTitle="No recommendations" emptyText="No recommendations are linked to this snapshot."
      listFilters={{}}
      filters={[]}
      rowKey={(r) => r.id}
      load={(p, signal) => listSnapshotRecommendations(websiteId, snapshotId, p, signal)}
      columns={[
        { header: 'Rule Code', cell: (r) => r.ruleCode },
        { header: 'Fix Type', cell: (r) => r.fixType ?? '—' },
        { header: 'Confidence', cell: (r) => r.confidenceBand ?? '—' },
        { header: 'Status', cell: (r) => <Chip value={r.status} /> },
        { header: 'Generated', cell: (r) => formatDateTime(r.generatedAt) },
        {
          header: 'Action',
          cell: (r) => (
            <Link to={`${RECOMMENDATIONS_PATH}/${r.id}?websiteId=${encodeURIComponent(websiteId)}&auditId=${encodeURIComponent(detail.audit.auditId)}`} className="so-pf__icon-link" aria-label={`View recommendation for ${r.ruleCode}`}><Eye size={16} /></Link>
          ),
        },
      ]}
    />
  );
}

export function PagesTab({ websiteId, detail, params, update }: TabProps) {
  const snapshotId = detail.audit.snapshotId;
  return (
    <MdTable<AmSnapshotPage, AmListParams>
      name="Snapshot pages" noun="pages" scope={`${websiteId}|${snapshotId}`} params={params} update={update}
      searchLabel="Search pages" searchPlaceholder="Search by URL..." emptyTitle="No pages" emptyText="No pages were recorded for this snapshot."
      listFilters={{ search: params.get('q')?.trim() || undefined }}
      filters={[]}
      rowKey={(r) => r.url}
      load={(p, signal) => listSnapshotPages(websiteId, snapshotId, p, signal)}
      columns={[
        { header: 'Page URL', cell: (r) => <UrlCell url={r.url} path={pagePath(r.url)} /> },
        { header: 'HTTP Status', cell: (r) => (r.statusCode == null ? <span className="so-am__na">Unavailable</span> : r.statusCode) },
        { header: 'Crawl Status', cell: (r) => <span>{r.status}{r.skippedReason ? <span className="so-text-muted"> ({r.skippedReason})</span> : null}</span> },
        { header: 'Title', cell: (r) => <Clip text={r.title} max={240} /> },
        { header: 'Depth', cell: (r) => r.depth },
        { header: 'Last Crawled', cell: (r) => formatDateTime(r.fetchedAt) },
      ]}
    />
  );
}

/** Execution details come from the stored snapshot, not from the current crawl job. The backend has no execution-log endpoint. */
export function LogTab({ detail: d }: Pick<TabProps, 'detail'>) {
  const a = d.audit;
  const x = d.execution;
  return (
    <div className="so-am__stack">
      {a.auditStatus === 'Failed' && <Alert variant="error">This audit failed{x?.stoppedEarlyNote ? `: ${x.stoppedEarlyNote}` : '.'}</Alert>}
      {a.auditStatus !== 'Failed' && x?.stoppedEarlyNote && <Alert variant="info">Partial completion: {x.stoppedEarlyNote}</Alert>}
      <dl className="so-am__facts">
        <div><dt>Audit type</dt><dd>{a.auditType}</dd></div>
        <div><dt>Status</dt><dd>{a.auditStatus}</dd></div>
        <div><dt>Rule-set version</dt><dd>{a.ruleSetVersion ?? 'Unavailable'}</dd></div>
        <div><dt>Requested</dt><dd>{formatDateTimeLong(x?.requestedAt)}</dd></div>
        <div><dt>Started</dt><dd>{formatDateTimeLong(a.startedAt)}</dd></div>
        <div><dt>Completed</dt><dd>{formatDateTimeLong(a.completedAt)}</dd></div>
        <div><dt>Duration</dt><dd>{durationText(x?.durationSeconds)}</dd></div>
        <div><dt>Pages discovered</dt><dd>{x?.pagesDiscovered == null ? 'Unavailable' : formatNumber(x.pagesDiscovered)}</dd></div>
        <div><dt>Pages fetched</dt><dd>{formatNumber(a.pagesScanned)}</dd></div>
        <div><dt>Pages skipped</dt><dd>{x?.pagesSkipped == null ? 'Unavailable' : formatNumber(x.pagesSkipped)}</dd></div>
        <div><dt>Pages failed</dt><dd>{x?.pagesFailed == null ? 'Unavailable' : formatNumber(x.pagesFailed)}</dd></div>
        {/* FE-CRAWL-LIMIT-001: only when the backend stored them for this audit */}
        {x?.duplicates != null && <div><dt>Duplicate URLs</dt><dd>{formatNumber(x.duplicates)}</dd></div>}
        {x?.skippedByPlanLimit != null && <div><dt>Skipped due to plan limit</dt><dd>{formatNumber(x.skippedByPlanLimit)}</dd></div>}
        {x?.pageLimit != null && <div><dt>Plan page limit</dt><dd>{formatNumber(x.pageLimit)} pages per website</dd></div>}
      </dl>
      <h3 className="so-card__title">Issue lifecycle activity in this audit</h3>
      {d.activity.length === 0 ? <div className="so-text-muted">No lifecycle changes were recorded for this audit.</div> : (
        <div className="so-table-scroll">
          <table className="so-table" aria-label="Lifecycle activity">
            <thead><tr><th scope="col">Time</th><th scope="col">Rule</th><th scope="col">Classification</th><th scope="col">Review status</th></tr></thead>
            <tbody>
              {d.activity.map((e) => (
                <tr key={e.id}>
                  <td>{formatDateTime(e.createdAt)}</td>
                  <td>{e.ruleCode}</td>
                  <td>{e.previousClassification ? <><LifecycleBadge value={e.previousClassification} /> → </> : null}<LifecycleBadge value={e.newClassification} /></td>
                  <td>{e.previousReviewStatus ? `${reviewStatusLabel(e.previousReviewStatus)} → ` : ''}{reviewStatusLabel(e.newReviewStatus)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
