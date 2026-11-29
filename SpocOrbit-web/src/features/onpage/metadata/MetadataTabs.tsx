import { useRef, type KeyboardEvent, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Eye } from '../../../components/icons';
import { listMetadataIssues, listMetadataPages, listMetadataRecommendations } from '../../../api/metadataAnalysisApi';
import type { PagedResult } from '../../../types';
import type { MdIssue, MdListParams, MdPageRow, MdRecommendation, MdSeverity } from '../../../types/metadataAnalysis';
import { formatDateTime, formatNumber, pagePath } from '../lib';
import { RowActions, type TabProps } from '../pageFacts/Controls';
import { pageDetailPath } from '../pageFacts/lib';
import { Chip, Clip, MdTable, UrlCell, type Column, type FilterDef } from './MdTable';
import {
  CONTENT_TYPES, HEADING_CATEGORIES, INDEXABILITY, ISSUE_CATEGORIES, ISSUE_STATUSES, MD_TABS, METADATA_CATEGORIES, PAGE_STATUSES, SEVERITIES,
  filtersFromUrl, issueDetailPath, kindLabel, pageStatusLabel, severityClass, type MdTab,
} from './lib';

// DG-ON-005: the four analysis tabs. Only the active tab is mounted, so only its dataset is requested.

const opts = (values: ReadonlyArray<string>) => values.map((v) => ({ value: v, label: v }));
const dash = (): ReactNode => <span className="so-text-muted" aria-label="Not available">—</span>;
const num = (n: number | null): ReactNode => (n === null ? dash() : formatNumber(n));

const Sev = ({ value }: { value: MdSeverity | null }) => (value ? <span className={severityClass(value)}>{value}</span> : dash());

/** A recommendation row plus the id of its issue, found by rule code (the recommendations endpoint carries no issue id). */
interface RecRow extends MdRecommendation {
  issueId: string | null;
}

/**
 * The recommendations endpoint is not paged, so the search, priority filter and paging are applied here. The rule codes are matched
 * to issue ids with one issues request (at most 15 rules), so every recommendation opens its issue.
 */
async function loadRecommendations(websiteId: string, auditId: string, p: MdListParams): Promise<PagedResult<RecRow>> {
  const [recs, issues] = await Promise.all([
    listMetadataRecommendations(websiteId, auditId),
    listMetadataIssues(websiteId, auditId, { pageNumber: 1, pageSize: 100 }),
  ]);
  const idOf = new Map(issues.items.map((i) => [i.ruleCode, i.id]));
  const q = p.search?.toLowerCase();
  const rows: RecRow[] = recs
    .filter((r) => (!p.severity || r.severity === p.severity) && (!q || [r.ruleCode, r.ruleName, r.recommendation].some((t) => t.toLowerCase().includes(q))))
    .map((r) => ({ ...r, issueId: idOf.get(r.ruleCode) ?? null }));
  const start = (p.pageNumber - 1) * p.pageSize;
  return { items: rows.slice(start, start + p.pageSize), page: p.pageNumber, pageSize: p.pageSize, totalCount: rows.length, totalPages: Math.max(1, Math.ceil(rows.length / p.pageSize)) };
}

interface PanelProps extends TabProps {
  tab: MdTab;
  /** Name of the rule chosen in the Metadata Issues by Type panel. */
  ruleLabel: string | null;
}

function TabPanel({ tab, ruleLabel, websiteId, auditId, params, update }: PanelProps) {
  const scope = `${websiteId}|${auditId}`;
  const listFilters = filtersFromUrl(tab, params);
  // Back from a detail page returns to this exact tab, filters and page.
  const from = params.toString();
  const detail = (id: string) => issueDetailPath(id, websiteId, auditId, from);
  const base = { scope, params, update };

  const issueColumns = (heading: boolean): Column<MdIssue>[] => [
    { header: 'Rule Code', sortKey: 'ruleCode', cell: (r) => r.ruleCode },
    { header: 'Rule Name', cell: (r) => <Link to={detail(r.id)}>{r.ruleName}</Link> },
    heading ? { header: 'Heading Issue Type', cell: (r) => <Chip value={kindLabel(r.issueKind)} /> } : { header: 'Category', sortKey: 'category', cell: (r) => r.category },
    { header: 'Severity', sortKey: 'severity', cell: (r) => <Sev value={r.severity} /> },
    { header: 'Affected Pages', sortKey: 'affectedPages', cell: (r) => formatNumber(r.affectedPages) },
    { header: 'Status', sortKey: 'status', cell: (r) => <Chip value={r.status} /> },
    { header: 'Evidence', cell: (r) => <Clip text={r.sampleEvidence} /> },
    { header: 'Recommendation', cell: (r) => <Clip text={r.recommendation} /> },
    {
      header: 'Actions',
      cell: (r) => <Link to={detail(r.id)} className="so-pf__icon-link" aria-label={`View ${r.ruleCode} details`}><Eye size={16} /></Link>,
    },
  ];
  const issueFilters = (categories: ReadonlyArray<string>): FilterDef[] => [
    { param: 'severity', label: 'Severity', options: opts(SEVERITIES) },
    { param: 'status', label: 'Status', options: opts(ISSUE_STATUSES) },
    { param: 'category', label: 'Category', options: opts(categories) },
  ];

  switch (tab) {
    case 'pages':
      return (
        <MdTable<MdPageRow>
          {...base} name="Analyzed pages" noun="pages" searchLabel="Search pages" searchPlaceholder="Search by URL, title or keyword..."
          emptyTitle="No pages to show" emptyText="This audit has no analyzed pages."
          listFilters={listFilters}
          filters={[
            { param: 'status', label: 'Status', options: PAGE_STATUSES.map((s) => ({ value: s, label: pageStatusLabel(s) })) },
            { param: 'indexability', label: 'Indexability', options: opts(INDEXABILITY) },
            { param: 'issueCategory', label: 'Issue Category', options: ISSUE_CATEGORIES },
            { param: 'contentType', label: 'Content Type', options: CONTENT_TYPES },
          ]}
          rowKey={(r) => r.crawlPageId}
          load={(p) => listMetadataPages(websiteId, auditId, p)}
          columns={[
            { header: 'Page URL', sortKey: 'url', cell: (r) => <UrlCell to={pageDetailPath(r.crawlPageId, websiteId, auditId)} url={r.url} path={pagePath(r.url)} /> },
            { header: 'Title', sortKey: 'title', cell: (r) => <Clip text={r.title} max={260} /> },
            { header: 'Canonical', sortKey: 'canonical', cell: (r) => <Clip text={r.canonicalUrl} max={160} /> },
            { header: 'Indexability', sortKey: 'indexability', cell: (r) => <Chip value={r.indexability} /> },
            { header: 'Issues', sortKey: 'issues', cell: (r) => formatNumber(r.issueCount) },
            { header: 'Word Count', sortKey: 'wordCount', cell: (r) => num(r.wordCount) },
            { header: 'Last Crawled', sortKey: 'lastCrawled', cell: (r) => formatDateTime(r.lastCrawledAt) },
            { header: 'Status', sortKey: 'status', cell: (r) => <Chip value={r.status} label={pageStatusLabel(r.status)} /> },
            {
              header: 'Actions',
              cell: (r) => {
                const to = pageDetailPath(r.crawlPageId, websiteId, auditId);
                return (
                  <span className="so-pf__actions">
                    <Link to={to} className="so-pf__icon-link" aria-label={`View details for ${pagePath(r.url)}`}><Eye size={16} /></Link>
                    <RowActions detailTo={to} pageUrl={r.url} label={pagePath(r.url)} />
                  </span>
                );
              },
            },
          ]}
        />
      );
    case 'metadata':
      return (
        <>
          {ruleLabel && (
            <p className="so-md__typefilter">
              Rule: <strong>{ruleLabel}</strong>{' '}
              <button type="button" className="so-tech__link-btn" onClick={() => update({ rule: undefined, page: undefined })}>Clear</button>
            </p>
          )}
          <MdTable<MdIssue>
            {...base} name="Metadata issues" noun="issues" searchLabel="Search metadata issues" searchPlaceholder="Search rule code, name or evidence..."
            emptyTitle="No metadata issues found" emptyText="This audit has no metadata findings."
            listFilters={listFilters} filters={issueFilters(METADATA_CATEGORIES)} rowKey={(r) => r.id}
            load={(p) => listMetadataIssues(websiteId, auditId, p)} columns={issueColumns(false)}
          />
        </>
      );
    case 'heading':
      return (
        <MdTable<MdIssue>
          {...base} name="Heading issues" noun="issues" searchLabel="Search heading issues" searchPlaceholder="Search rule code, name or evidence..."
          emptyTitle="No heading issues found" emptyText="This audit has no heading findings."
          listFilters={listFilters} filters={issueFilters(HEADING_CATEGORIES)} rowKey={(r) => r.id}
          load={(p) => listMetadataIssues(websiteId, auditId, p)} columns={issueColumns(true)}
        />
      );
    case 'recommendations':
      return (
        <MdTable<RecRow>
          {...base} name="Recommendations" noun="recommendations" searchLabel="Search recommendations" searchPlaceholder="Search recommendations..."
          emptyTitle="No recommendations" emptyText="This audit has no open issues to recommend on."
          listFilters={listFilters} filters={[{ param: 'severity', label: 'Priority', options: opts(SEVERITIES) }]} rowKey={(r) => r.ruleCode}
          load={(p) => loadRecommendations(websiteId, auditId, p)}
          columns={[
            { header: 'Recommendation', cell: (r) => (r.issueId ? <Link to={detail(r.issueId)}>{r.ruleName}</Link> : r.ruleName) },
            { header: 'Rule Code', cell: (r) => r.ruleCode },
            { header: 'Issue Type', cell: (r) => r.issueType },
            { header: 'Affected Pages', cell: (r) => formatNumber(r.affectedPages) },
            { header: 'Description', cell: (r) => <Clip text={r.lengthGuidance ? `${r.recommendation} ${r.lengthGuidance}` : r.recommendation} max={320} /> },
            { header: 'Priority', cell: (r) => <Sev value={r.severity} /> },
            { header: 'Related Issue', cell: (r) => (r.issueId ? <Link to={detail(r.issueId)} aria-label={`View issue for ${r.ruleName}`}>View issue</Link> : dash()) },
          ]}
        />
      );
  }
}

interface TabsProps extends TabProps {
  active: MdTab;
  onSelect: (tab: MdTab) => void;
  /** Tab counts from the summary; a missing count shows no number. */
  counts: Record<MdTab, number | null>;
  ruleLabel: string | null;
}

/** ARIA tablist (arrow, Home and End keys). Switching tabs only changes the `tab` query value; website and audit are kept. */
export function MetadataTabs({ active, onSelect, counts, ...p }: TabsProps) {
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});
  const onKeyDown = (e: KeyboardEvent) => {
    const i = MD_TABS.findIndex((t) => t.key === active);
    let next = -1;
    if (e.key === 'ArrowRight') next = (i + 1) % MD_TABS.length;
    else if (e.key === 'ArrowLeft') next = (i - 1 + MD_TABS.length) % MD_TABS.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = MD_TABS.length - 1;
    if (next < 0) return;
    e.preventDefault();
    onSelect(MD_TABS[next].key);
    refs.current[MD_TABS[next].key]?.focus();
  };

  return (
    <div className="so-pf-tabs-card">
      <div className="so-pf-tabs" role="tablist" aria-label="Metadata and heading analysis" onKeyDown={onKeyDown}>
        {MD_TABS.map((t) => {
          const selected = t.key === active;
          const count = counts[t.key];
          return (
            <button
              key={t.key}
              ref={(el) => { refs.current[t.key] = el; }}
              type="button"
              role="tab"
              id={`md-tab-${t.key}`}
              aria-selected={selected}
              aria-controls="md-tabpanel"
              tabIndex={selected ? 0 : -1}
              className="so-pf-tab"
              onClick={() => onSelect(t.key)}
            >
              {t.label}{count !== null ? ` (${formatNumber(count)})` : ''}
            </button>
          );
        })}
      </div>
      <div className="so-pf-tabpanel" role="tabpanel" id="md-tabpanel" aria-labelledby={`md-tab-${active}`}>
        {/* key = tab: each tab gets fresh request state, so one tab's rows are never drawn with another tab's columns. */}
        <TabPanel key={active} tab={active} {...p} />
      </div>
    </div>
  );
}
