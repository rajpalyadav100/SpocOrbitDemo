import { useRef, useState, type KeyboardEvent } from 'react';
import { Link } from 'react-router-dom';
import { Eye } from '../../../components/icons';
import { listStructuredDataEntities, listStructuredDataIssues, listStructuredDataPages } from '../../../api/structuredDataApi';
import type { SdEntity, SdIssue, SdListParams, SdPage, SdSummary, SdTabKey } from '../../../types/structuredData';
import { formatDateTime, formatNumber, pagePath } from '../lib';
import type { TabProps } from '../pageFacts/Controls';
import { pageDetailPath, safeHttpUrl } from '../pageFacts/lib';
import { Clip, MdTable, UrlCell } from '../metadata/MdTable';
import { ActionMenu, type MenuItem } from '../sitemap/ActionMenu';
import { IgnoreIssueDialog } from './IgnoreIssueDialog';
import { EligibilityBadge, FormatText, IssueStatusBadge, ParsingBadge, SeverityBadge, ValidationBadge } from './StatusBadges';
import { ACTION_LABEL, statusActions } from '../linksImages/lib';
import type { IssueStatusApi } from './useStructuredDataActions';
import {
  ISSUE_STATUSES, PARSING_STATUSES, SD_RULES, SD_TABS, SEVERITIES, SOURCE_FORMATS, VALIDATION_STATUSES, entitiesOfTypePath, entityDetailPath, filtersFromUrl,
  fixTaskPath, issueDetailPath, sdLabel,
} from './lib';

// FE-ON-009: the five dashboard tabs. Issues, Pages and Entities load from the server (filtering and paging are the server's) and only the active tab is mounted.
// The backend has no schema-types list or history endpoint, so those two tabs show only what it does send.

const opts = (values: ReadonlyArray<string>) => values.map((v) => ({ value: v, label: sdLabel(v) }));
const dash = () => <span className="so-text-muted" aria-label="Not available">—</span>;

/** A page URL that opens the page's detail (Page Facts) and has a Copy URL button. */
function PageUrl({ url, crawlPageId, websiteId, auditId }: { url: string; crawlPageId: string; websiteId: string; auditId: string }) {
  return <UrlCell to={pageDetailPath(crawlPageId, websiteId, auditId)} url={url} path={pagePath(url)} />;
}

interface PanelProps extends TabProps {
  tab: SdTabKey;
  summary: SdSummary;
  canWrite: boolean;
  statusApi: IssueStatusApi;
  /** Bumped after a status change or a new run so the table reloads from the backend. */
  tableVersion: number;
}

function TabPanel({ tab, summary, canWrite, statusApi, tableVersion, websiteId, auditId, params, update }: PanelProps) {
  // GAP-10: the issue being ignored and the scope the user chose (this audit, or the rule for the whole website).
  const [ignoring, setIgnoring] = useState<{ issue: SdIssue; scope: 'IgnoredThisRun' | 'Ignored' } | null>(null);
  const scope = `${websiteId}|${auditId}|${tableVersion}`;
  const schemaOptions = (summary.schemaTypes ?? []).map((b) => ({ value: b.key, label: b.label }));
  const listFilters = filtersFromUrl(tab, params, schemaOptions.map((o) => o.value));
  // Back from a detail page returns to this exact tab, filters and page.
  const from = params.toString();
  const base = { scope, params, update };
  const schemaFilter = { param: 'schemaType', label: 'Schema Type', options: schemaOptions };

  switch (tab) {
    case 'issues': {
      const detail = (id: string) => issueDetailPath(id, websiteId, auditId, from);
      const confirmIgnore = async () => {
        if (!ignoring) return;
        await statusApi.change(ignoring.issue.id, ignoring.scope);
        setIgnoring(null);
      };
      return (
        <>
          <MdTable<SdIssue, SdListParams>
            {...base} name="Structured data issues" noun="issues" searchLabel="Search structured data issues" searchPlaceholder="Search by URL, rule or keyword..."
            emptyTitle="No structured data issues found" emptyText="No validation findings were reported for this audit."
            listFilters={listFilters} rowKey={(r) => r.id}
            filters={[
              { param: 'status', label: 'Status', options: opts(ISSUE_STATUSES) },
              { param: 'severity', label: 'Severity', options: opts(SEVERITIES) },
              schemaFilter,
              { param: 'rule', label: 'Rule Code', options: [...SD_RULES] },
            ]}
            load={(p, signal) => listStructuredDataIssues(websiteId, auditId, p, signal)}
            columns={[
              { header: 'Rule Code', cell: (r) => <Link to={detail(r.id)}>{r.ruleCode}</Link> },
              { header: 'Rule Name', cell: (r) => r.ruleName },
              { header: 'Schema Type', cell: (r) => r.schemaType || dash() },
              { header: 'Category', cell: (r) => r.category },
              { header: 'Severity', cell: (r) => <SeverityBadge value={r.severity} /> },
              { header: 'Affected Pages', cell: (r) => formatNumber(r.affectedPages) },
              { header: 'Status', cell: (r) => <IssueStatusBadge value={r.status} /> },
              { header: 'Evidence', cell: (r) => <Clip text={r.exampleEvidence} /> },
              { header: 'Recommendation', cell: (r) => <Clip text={r.recommendation} /> },
              {
                header: 'Actions',
                cell: (r) => {
                  const items: MenuItem[] = [{ label: 'View details', to: detail(r.id) }];
                  if (canWrite) {
                    // GAP-10: Mark as Fixed and Ignore This Run apply to this audit only, Ignore Rule to the whole website; both ignores ask first.
                    const disabled = statusApi.busyId === r.id;
                    for (const a of statusActions(r)) {
                      items.push(a === 'IgnoredThisRun' || a === 'Ignored'
                        ? { label: ACTION_LABEL[a], onSelect: () => setIgnoring({ issue: r, scope: a }), disabled }
                        : { label: ACTION_LABEL[a], onSelect: () => void statusApi.change(r.id, a), disabled });
                    }
                    items.push({ label: 'Create Fix Task', to: fixTaskPath(websiteId, auditId) });
                  }
                  return (
                    <span className="so-pf__actions">
                      <Link to={detail(r.id)} className="so-pf__icon-link" aria-label={`View structured data issue ${r.ruleCode} details`} title="View details"><Eye size={16} /></Link>
                      <ActionMenu label={r.ruleCode} items={items} />
                    </span>
                  );
                },
              },
            ]}
          />
          {ignoring && (
            <IgnoreIssueDialog ruleCode={ignoring.issue.ruleCode} scope={ignoring.scope} busy={statusApi.busyId === ignoring.issue.id} onConfirm={() => void confirmIgnore()}
              onClose={() => setIgnoring(null)} />
          )}
        </>
      );
    }
    case 'pages':
      return (
        <MdTable<SdPage, SdListParams>
          {...base} name="Structured data pages" noun="pages" searchLabel="Search pages" searchPlaceholder="Search by page URL..."
          emptyTitle="No pages with structured data" emptyText="No page in this audit has detected structured data. Pages without it are not listed."
          listFilters={listFilters} rowKey={(r) => r.crawlPageId}
          filters={[
            schemaFilter,
            { param: 'parsing', label: 'Parsing', options: opts(PARSING_STATUSES) },
            { param: 'validation', label: 'Validation', options: opts(VALIDATION_STATUSES) },
          ]}
          load={(p, signal) => listStructuredDataPages(websiteId, auditId, p, signal)}
          columns={[
            { header: 'Page URL', cell: (r) => <PageUrl url={r.url} crawlPageId={r.crawlPageId} websiteId={websiteId} auditId={auditId} /> },
            { header: 'Schema Types', cell: (r) => ((r.schemaTypes ?? []).length ? r.schemaTypes.join(', ') : dash()) },
            { header: 'Entity Count', cell: (r) => formatNumber(r.entityCount) },
            { header: 'Parsing Status', cell: (r) => <ParsingBadge value={r.parsingStatus} /> },
            { header: 'Validation Status', cell: (r) => <ValidationBadge value={r.validationStatus} /> },
            { header: 'Issues', cell: (r) => formatNumber(r.issueCount) },
            { header: 'Last Crawled', cell: (r) => (r.lastCrawledAt ? formatDateTime(r.lastCrawledAt) : dash()) },
            {
              header: 'Actions',
              cell: (r) => {
                const href = safeHttpUrl(r.url);
                const items: MenuItem[] = [{ label: 'View details', to: pageDetailPath(r.crawlPageId, websiteId, auditId) }, ...(href ? [{ label: 'Open page URL', href }] : [])];
                return (
                  <span className="so-pf__actions">
                    <Link to={pageDetailPath(r.crawlPageId, websiteId, auditId)} className="so-pf__icon-link" aria-label={`View details of ${pagePath(r.url)}`} title="View details"><Eye size={16} /></Link>
                    <ActionMenu label={pagePath(r.url)} items={items} />
                  </span>
                );
              },
            },
          ]}
        />
      );
    case 'entities': {
      const detail = (id: string) => entityDetailPath(id, websiteId, auditId, from);
      return (
        <MdTable<SdEntity, SdListParams>
          {...base} name="Schema entities" noun="entities" searchLabel="Search schema entities" searchPlaceholder="Search by entity or page URL..."
          emptyTitle="No schema entities found" emptyText="No structured data entities were detected in this audit."
          listFilters={listFilters} rowKey={(r) => r.id}
          filters={[
            schemaFilter,
            { param: 'format', label: 'Source Format', options: opts(SOURCE_FORMATS) },
            { param: 'parsing', label: 'Parsing Status', options: opts(PARSING_STATUSES) },
            { param: 'validation', label: 'Validation Status', options: opts(VALIDATION_STATUSES) },
          ]}
          load={(p, signal) => listStructuredDataEntities(websiteId, auditId, p, signal)}
          columns={[
            { header: 'Entity Name', cell: (r) => <Link to={detail(r.id)}>{r.entityName || `Unnamed ${r.schemaType ?? 'entity'}`}</Link> },
            { header: 'Schema Type', cell: (r) => r.schemaType || dash() },
            { header: 'Page URL', cell: (r) => <PageUrl url={r.pageUrl} crawlPageId={r.crawlPageId} websiteId={websiteId} auditId={auditId} /> },
            { header: 'Source Format', cell: (r) => <FormatText values={r.sourceFormat} /> },
            { header: 'Parsing Status', cell: (r) => <ParsingBadge value={r.parsingStatus} /> },
            { header: 'Validation Status', cell: (r) => <ValidationBadge value={r.validationStatus} /> },
            { header: 'Rich-result Eligibility', cell: (r) => <EligibilityBadge value={r.richResultEligibility} /> },
            { header: 'Validator Version', cell: (r) => r.validatorVersion || dash() },
            { header: 'Detected At', cell: (r) => (r.detectedAt ? formatDateTime(r.detectedAt) : dash()) },
            {
              header: 'Actions',
              cell: (r) => (
                <span className="so-pf__actions">
                  <Link to={detail(r.id)} className="so-pf__icon-link" aria-label={`View details of entity ${r.entityName ?? r.schemaType ?? ''}`} title="View details"><Eye size={16} /></Link>
                  <ActionMenu label={r.entityName ?? r.schemaType ?? 'entity'} items={[{ label: 'View details', to: detail(r.id) }]} />
                </span>
              ),
            },
          ]}
        />
      );
    }
    case 'types': {
      // The summary's schema type distribution is the backend's only per-type data: entity counts, without a valid/invalid split.
      const types = summary.schemaTypes ?? [];
      if (types.length === 0) return <div className="so-empty"><div className="so-empty__title">No schema types detected</div><div className="so-text-muted">No structured data types were detected in this audit.</div></div>;
      return (
        <div>
          <div className="so-table-scroll">
            <table className="so-table so-md__table" aria-label="Schema types">
              <thead><tr><th scope="col">Schema Type</th><th scope="col">Detected Entities</th><th scope="col">Actions</th></tr></thead>
              <tbody>
                {types.map((t) => (
                  <tr key={t.key}>
                    <td>{t.label}</td>
                    <td>{formatNumber(t.count)}</td>
                    <td><Link to={entitiesOfTypePath(t.key, websiteId, auditId)} aria-label={`View ${t.label} entities`}>View entities</Link></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="so-text-muted so-small mt-2 mb-0">Affected page, valid, invalid and warning counts per type are not provided by the backend yet.</p>
        </div>
      );
    }
    case 'history':
      return (
        <div className="so-empty">
          <div className="so-empty__title">Validation history is not available yet</div>
          <div className="so-text-muted">The backend has no validation history endpoint. The history of a single issue is shown on its detail page.</div>
        </div>
      );
  }
}

interface TabsProps extends TabProps {
  active: SdTabKey;
  onSelect: (tab: SdTabKey) => void;
  summary: SdSummary;
  canWrite: boolean;
  statusApi: IssueStatusApi;
  tableVersion: number;
}

/** ARIA tablist (arrow, Home and End keys). Switching tabs only changes the `tab` query value; website and audit are kept. */
export function StructuredDataTabs({ active, onSelect, summary, ...p }: TabsProps) {
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});
  const counts: Partial<Record<SdTabKey, number>> = {
    issues: summary.totalIssues, pages: summary.pagesWithStructuredData, entities: summary.totalEntities, types: (summary.schemaTypes ?? []).length,
  };
  const onKeyDown = (e: KeyboardEvent) => {
    const i = SD_TABS.findIndex((t) => t.key === active);
    let next = -1;
    if (e.key === 'ArrowRight') next = (i + 1) % SD_TABS.length;
    else if (e.key === 'ArrowLeft') next = (i - 1 + SD_TABS.length) % SD_TABS.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = SD_TABS.length - 1;
    if (next < 0) return;
    e.preventDefault();
    onSelect(SD_TABS[next].key);
    refs.current[SD_TABS[next].key]?.focus();
  };

  return (
    <div className="so-pf-tabs-card">
      <div className="so-pf-tabs" role="tablist" aria-label="Structured data" onKeyDown={onKeyDown}>
        {SD_TABS.map((t) => (
          <button
            key={t.key}
            ref={(el) => { refs.current[t.key] = el; }}
            type="button"
            role="tab"
            id={`sd-tab-${t.key}`}
            aria-selected={t.key === active}
            aria-controls="sd-tabpanel"
            tabIndex={t.key === active ? 0 : -1}
            className="so-pf-tab"
            onClick={() => onSelect(t.key)}
          >
            {t.label}{counts[t.key] === undefined ? '' : ` (${formatNumber(counts[t.key]!)})`}
          </button>
        ))}
      </div>
      <div className="so-pf-tabpanel" role="tabpanel" id="sd-tabpanel" aria-labelledby={`sd-tab-${active}`}>
        {/* key = tab: each tab gets fresh request state, so one tab's rows are never drawn with another tab's columns. */}
        <TabPanel key={active} tab={active} summary={summary} {...p} />
      </div>
    </div>
  );
}
