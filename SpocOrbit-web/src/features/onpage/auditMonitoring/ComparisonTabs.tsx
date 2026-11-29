import type { PagedResult } from '../../../types';
import type { AmComparedIssue, AmComparison, AmListParams, AmPageChange } from '../../../types/auditMonitoring';
import { formatNumber, pagePath } from '../lib';
import { Chip, MdTable, UrlCell } from '../metadata/MdTable';
import { LifecycleBadge, Score } from './Bits';
import { CLASSIFICATIONS, RESULT_TEXT, oneOf, resultOf, severityOptions, SEVERITIES, signed } from './lib';

// FE-ON-013-F1.5: the three comparison tabs. The backend returns the whole comparison in one response, so the issue and page lists are
// filtered and paged here. Score and category differences are never shown as a difference when the rule-set versions differ.

type Update = (patch: Record<string, string | undefined>) => void;

export function MetricsTab({ comparison: c }: { comparison: AmComparison }) {
  const r = c.comparison;
  const comparable = !r.ruleSetVersionsDiffer;
  const rows = [
    ...r.scoreDifferences.map((m) => ({ key: `score-${m.metric}`, label: `${m.metric[0].toUpperCase()}${m.metric.slice(1)} score`, previous: m.from, current: m.to, delta: m.delta, higherIsBetter: true, isScore: true })),
    ...r.categoryDifferences.map((m) => ({ key: `cat-${m.category}`, label: `${m.category} issues`, previous: m.from, current: m.to, delta: m.delta, higherIsBetter: false, isScore: false })),
  ];
  if (rows.length === 0) return <div className="so-empty"><div className="so-empty__title">No metrics to compare</div><div className="so-text-muted">The backend returned no comparable metrics for these audits.</div></div>;
  return (
    <div className="so-table-scroll">
      <table className="so-table" aria-label="Metric comparison">
        <thead><tr><th scope="col">Metric</th><th scope="col">Previous</th><th scope="col">Current</th><th scope="col">Difference</th><th scope="col">Result</th></tr></thead>
        <tbody>
          {rows.map((m) => {
            const res = resultOf(m.delta, m.higherIsBetter, comparable);
            const t = RESULT_TEXT[res];
            return (
              <tr key={m.key}>
                <th scope="row">{m.label}</th>
                <td>{m.isScore ? <Score value={m.previous} /> : formatNumber(m.previous ?? 0)}</td>
                <td>{m.isScore ? <Score value={m.current} /> : formatNumber(m.current ?? 0)}</td>
                <td>{res === 'NotComparable' ? <span className="so-am__na">Not comparable</span> : signed(m.delta)}</td>
                <td><span className={`so-am__badge so-am__badge--res-${res.toLowerCase()}`}><span aria-hidden="true">{t.glyph}</span> {t.label}</span></td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}

interface ListProps {
  websiteId: string;
  comparison: AmComparison;
  params: URLSearchParams;
  update: Update;
}

/** Filters and pages an in-memory list into the shape the shared table expects. */
function paged<T>(all: T[], p: { pageNumber: number; pageSize: number }): PagedResult<T> {
  const start = (p.pageNumber - 1) * p.pageSize;
  return { items: all.slice(start, start + p.pageSize), page: p.pageNumber, pageSize: p.pageSize, totalCount: all.length, totalPages: Math.max(1, Math.ceil(all.length / p.pageSize)) };
}
const matches = (q: string | undefined, ...fields: Array<string | null | undefined>) => !q || fields.some((f) => f?.toLowerCase().includes(q.toLowerCase()));

const COUNT_OF = { New: 'new', Resolved: 'resolved', Persistent: 'persistent', Regressed: 'regressed' } as const;

export function IssueChangesTab({ websiteId, comparison: c, params, update }: ListProps) {
  const active = oneOf(params.get('classification'), CLASSIFICATIONS);
  const severity = oneOf(params.get('severity'), SEVERITIES);
  const q = params.get('q')?.trim() || undefined;
  return (
    <div>
      <div className="so-am__classtabs" role="group" aria-label="Filter by classification">
        <button type="button" className="so-am__classtab" aria-pressed={!active} onClick={() => update({ classification: undefined, page: undefined })}>All</button>
        {CLASSIFICATIONS.map((k) => (
          <button key={k} type="button" className="so-am__classtab" aria-pressed={active === k} onClick={() => update({ classification: k, page: undefined })}>{k} ({formatNumber(c.comparison.totals[COUNT_OF[k]])})</button>
        ))}
      </div>
      <MdTable<AmComparedIssue, AmListParams>
        name="Issue changes" noun="issues" scope={`${websiteId}|${c.id}|${active ?? 'all'}`} params={params} update={update}
        searchLabel="Search issue changes" searchPlaceholder="Search by rule code or URL..." emptyTitle={active ? `No ${active.toLowerCase()} issues` : 'No issue changes'} emptyText="No issues were found for this selection."
        listFilters={{ search: q, severity }}
        filters={[{ param: 'severity', label: 'Severity', options: severityOptions }]}
        rowKey={(r) => `${r.fingerprint}|${r.classification}`}
        load={async (p) => paged(c.comparison.issues.filter((i) => (!active || i.classification === active) && (!severity || i.severity === severity) && matches(q, i.ruleCode, i.pageUrl)), p)}
        columns={[
          { header: 'Rule Code', cell: (r) => r.ruleCode },
          { header: 'Page URL', cell: (r) => (r.pageUrl ? <UrlCell url={r.pageUrl} path={pagePath(r.pageUrl)} /> : <span className="so-am__na">—</span>) },
          { header: 'Category', cell: (r) => r.category ?? '—' },
          { header: 'Severity', cell: (r) => <Chip value={r.severity} /> },
          { header: 'Classification', cell: (r) => <LifecycleBadge value={r.classification} /> },
        ]}
      />
    </div>
  );
}

export function PageChangesTab({ websiteId, comparison: c, params, update }: ListProps) {
  const q = params.get('q')?.trim() || undefined;
  const pc = c.comparison.pageChanges;
  return (
    <div className="so-am__stack">
      <p className="mb-0">Added {formatNumber(pc.added)} · Removed {formatNumber(pc.removed)} · Status changed {formatNumber(pc.statusChanged)} · Content changed {formatNumber(pc.contentChanged)}</p>
      {pc.truncated && <p className="so-text-muted mb-0">Only the first {formatNumber(pc.items.length)} page changes are listed.</p>}
      <MdTable<AmPageChange, AmListParams>
        name="Page changes" noun="pages" scope={`${websiteId}|${c.id}`} params={params} update={update}
        searchLabel="Search pages" searchPlaceholder="Search by URL..." emptyTitle="No page changes" emptyText="No page-level changes were found between these audits."
        listFilters={{ search: q }}
        filters={[]}
        rowKey={(r) => `${r.url}|${r.change}`}
        load={async (p) => paged(pc.items.filter((i) => matches(q, i.url)), p)}
        columns={[
          { header: 'Page URL', cell: (r) => <UrlCell url={r.url} path={pagePath(r.url)} /> },
          { header: 'Change', cell: (r) => <Chip value={r.change} /> },
        ]}
      />
    </div>
  );
}
