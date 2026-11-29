import { useRef, type KeyboardEvent, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Eye } from '../../../components/icons';
import { listContentIssues, listContentPages, listContentSimilarity } from '../../../api/contentQualityApi';
import type { PagedResult } from '../../../types';
import type { CqIssue, CqListParams, CqPageRow, CqSeverity, CqSimilarityRow, CqSummary } from '../../../types/contentQuality';
import { formatDateTime, formatNumber, pagePath } from '../lib';
import { RowActions, type TabProps } from '../pageFacts/Controls';
import { pageDetailPath } from '../pageFacts/lib';
import { Chip, Clip, MdTable, UrlCell, type FilterDef } from '../metadata/MdTable';
import { SEVERITIES, severityClass } from '../metadata/lib';
import {
  CQ_TABS, ISSUE_STATUSES, PAGE_ISSUE_OPTIONS, PAGE_STATUSES, PAGE_TYPES, SIMILARITY_KINDS, SIMILARITY_RULE,
  filtersFromUrl, issueDetailPath, similarityText, spaced, type CqTab,
} from './lib';

// DG-ON-006: the four tabs. Only the active tab is mounted, so only its dataset is requested.

const opts = (values: ReadonlyArray<string>) => values.map((v) => ({ value: v, label: spaced(v) }));
const dash = (): ReactNode => <span className="so-text-muted" aria-label="Not available">—</span>;

const Sev = ({ value }: { value: CqSeverity }) => <span className={severityClass(value)}>{value}</span>;
const StatusChip = ({ value }: { value: string }) => <Chip value={value} label={spaced(value)} />;

/** A candidate plus the id of the issue that explains it (null when the issues list has no such rule). */
interface SimilarityRow extends CqSimilarityRow {
  issueId: string | null;
}

const ALL_ISSUES: CqListParams = { pageNumber: 1, pageSize: 100 };

/** A candidate has no issue id, so it is matched by the rule code of its kind with one issues request (a handful of rules). */
async function loadSimilarity(websiteId: string, auditId: string, p: CqListParams): Promise<PagedResult<SimilarityRow>> {
  const [pairs, issues] = await Promise.all([listContentSimilarity(websiteId, auditId, p), listContentIssues(websiteId, auditId, ALL_ISSUES)]);
  const idOf = new Map(issues.items.map((i) => [i.ruleCode, i.id]));
  return { ...pairs, items: pairs.items.map((r) => ({ ...r, issueId: idOf.get(SIMILARITY_RULE[r.kind]) ?? null })) };
}

/**
 * The backend has no recommendations endpoint: each issue carries its recommendation. The rules that affect pages are shown, and the
 * search, priority filter and paging are applied here (at most a handful of rules).
 */
async function loadRecommendations(websiteId: string, auditId: string, p: CqListParams): Promise<PagedResult<CqIssue>> {
  const issues = await listContentIssues(websiteId, auditId, ALL_ISSUES);
  const q = p.search?.toLowerCase();
  const rows = issues.items.filter((i) => i.affectedPages > 0 && (!p.severity || i.severity === p.severity)
    && (!q || [i.ruleCode, i.ruleName, i.recommendation].some((t) => t.toLowerCase().includes(q))));
  const start = (p.pageNumber - 1) * p.pageSize;
  return { items: rows.slice(start, start + p.pageSize), page: p.pageNumber, pageSize: p.pageSize, totalCount: rows.length, totalPages: Math.max(1, Math.ceil(rows.length / p.pageSize)) };
}

interface PanelProps extends TabProps {
  tab: CqTab;
  summary: CqSummary;
}

function TabPanel({ tab, summary, websiteId, auditId, params, update }: PanelProps) {
  const scope = `${websiteId}|${auditId}`;
  const allowed = { categories: summary.categories.map((c) => c.category), rules: summary.rules.map((r) => r.ruleCode) };
  const listFilters = filtersFromUrl(tab, params, allowed);
  // Back from a detail page returns to this exact tab, filters and page.
  const from = params.toString();
  const detail = (id: string) => issueDetailPath(id, websiteId, auditId, from);
  const base = { scope, params, update };

  const issueFilters: FilterDef[] = [
    { param: 'status', label: 'Status', options: opts(ISSUE_STATUSES) },
    { param: 'severity', label: 'Severity', options: opts(SEVERITIES) },
    { param: 'category', label: 'Category', options: summary.categories.map((c) => ({ value: c.category, label: c.label })) },
    { param: 'rule', label: 'Rule', options: summary.rules.map((r) => ({ value: r.ruleCode, label: `${r.ruleCode} — ${r.ruleName}` })) },
  ];

  switch (tab) {
    case 'issues':
      return (
        <MdTable<CqIssue, CqListParams>
          {...base} name="Content issues" noun="issues" searchLabel="Search content issues" searchPlaceholder="Search by rule, URL, or keyword..."
          emptyTitle="No content issues found" emptyText="This audit has no content quality findings."
          listFilters={listFilters} filters={issueFilters} rowKey={(r) => r.id}
          load={(p) => listContentIssues(websiteId, auditId, p)}
          columns={[
            { header: 'Rule Code', sortKey: 'ruleCode', cell: (r) => <Link to={detail(r.id)}>{r.ruleCode}</Link> },
            { header: 'Rule Name', cell: (r) => r.ruleName },
            { header: 'Category', sortKey: 'category', cell: (r) => r.category },
            { header: 'Severity', sortKey: 'severity', cell: (r) => <Sev value={r.severity} /> },
            { header: 'Affected Pages', sortKey: 'affectedPages', cell: (r) => formatNumber(r.affectedPages) },
            { header: 'Status', sortKey: 'status', cell: (r) => <StatusChip value={r.status} /> },
            { header: 'Evidence (Example)', cell: (r) => <Clip text={r.sampleEvidence} /> },
            { header: 'Recommendation', cell: (r) => <Clip text={r.recommendation} /> },
            { header: 'Actions', cell: (r) => <Link to={detail(r.id)} className="so-pf__icon-link" aria-label={`View ${r.ruleCode} details`}><Eye size={16} /></Link> },
          ]}
        />
      );
    case 'pages':
      return (
        <MdTable<CqPageRow, CqListParams>
          {...base} name="Analyzed pages" noun="pages" searchLabel="Search pages" searchPlaceholder="Search by URL, title or keyword..."
          emptyTitle="No pages to show" emptyText="This audit has no analyzed pages."
          listFilters={listFilters} rowKey={(r) => r.crawlPageId}
          filters={[
            { param: 'status', label: 'Status', options: opts(PAGE_STATUSES) },
            { param: 'pageType', label: 'Content Type', options: opts(PAGE_TYPES) },
            { param: 'issueState', label: 'Issues', options: PAGE_ISSUE_OPTIONS },
          ]}
          load={(p) => listContentPages(websiteId, auditId, p)}
          columns={[
            { header: 'Page URL', sortKey: 'url', cell: (r) => <UrlCell to={pageDetailPath(r.crawlPageId, websiteId, auditId)} url={r.url} path={pagePath(r.url)} /> },
            { header: 'Title', sortKey: 'title', cell: (r) => <Clip text={r.title} max={260} /> },
            { header: 'Content Type', sortKey: 'pageType', cell: (r) => r.pageType },
            { header: 'Word Count', sortKey: 'wordCount', cell: (r) => (r.wordCount == null ? dash() : formatNumber(r.wordCount)) },
            { header: 'Content Quality', sortKey: 'score', cell: (r) => (r.qualityScore == null ? dash() : `${Math.round(r.qualityScore)} / 100`) },
            { header: 'Similarity', cell: (r) => (r.similarityGroupId ? <Chip value="Similarity candidate" /> : dash()) },
            { header: 'Issues', sortKey: 'issues', cell: (r) => formatNumber(r.issueCount) },
            { header: 'Last Crawled', sortKey: 'lastCrawled', cell: (r) => formatDateTime(r.lastCrawledAt) },
            { header: 'Status', sortKey: 'status', cell: (r) => <StatusChip value={r.status} /> },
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
    case 'similarity':
      return (
        <>
          <p className="so-text-muted so-small">
            These are similarity candidates: pages whose main content is identical or highly similar. They are for review; they are not confirmed duplicates and not a ranking penalty.
          </p>
          <MdTable<SimilarityRow, CqListParams>
            {...base} name="Similarity candidates" noun="candidates" searchLabel="Search similarity candidates" searchPlaceholder="Search by URL..."
            emptyTitle="No similarity candidates" emptyText="This audit has no similar content candidates."
            listFilters={listFilters} filters={[{ param: 'kind', label: 'Match', options: opts(SIMILARITY_KINDS) }]} rowKey={(r) => `${r.primaryPageId}|${r.similarPageId}`}
            load={(p) => loadSimilarity(websiteId, auditId, p)}
            columns={[
              { header: 'Primary Page', cell: (r) => <UrlCell to={pageDetailPath(r.primaryPageId, websiteId, auditId)} url={r.primaryUrl} path={pagePath(r.primaryUrl)} /> },
              { header: 'Similar Page', cell: (r) => <UrlCell to={pageDetailPath(r.similarPageId, websiteId, auditId)} url={r.similarUrl} path={pagePath(r.similarUrl)} /> },
              { header: 'Similarity', cell: (r) => <span className="so-cq-sim">{similarityText(r.score)}</span> },
              { header: 'Match', cell: (r) => <Chip value={r.kind} /> },
              {
                header: 'Actions',
                cell: (r) => (r.issueId
                  ? <Link to={detail(r.issueId)} className="so-pf__icon-link" aria-label={`View details for ${pagePath(r.primaryUrl)} and ${pagePath(r.similarUrl)}`}><Eye size={16} /></Link>
                  : dash()),
              },
            ]}
          />
        </>
      );
    case 'recommendations':
      return (
        <MdTable<CqIssue, CqListParams>
          {...base} name="Recommendations" noun="recommendations" searchLabel="Search recommendations" searchPlaceholder="Search recommendations..."
          emptyTitle="No recommendations" emptyText="This audit has no open issues to recommend on."
          listFilters={listFilters} filters={[{ param: 'severity', label: 'Priority', options: opts(SEVERITIES) }]} rowKey={(r) => r.id}
          load={(p) => loadRecommendations(websiteId, auditId, p)}
          columns={[
            { header: 'Recommendation', cell: (r) => <Link to={detail(r.id)}>{r.ruleName}</Link> },
            { header: 'Rule Code', cell: (r) => r.ruleCode },
            { header: 'Affected Pages', cell: (r) => formatNumber(r.affectedPages) },
            { header: 'Description', cell: (r) => <Clip text={r.recommendation} max={320} /> },
            { header: 'Priority', cell: (r) => <Sev value={r.severity} /> },
            { header: 'Status', cell: (r) => <StatusChip value={r.status} /> },
            { header: 'Actions', cell: (r) => <Link to={detail(r.id)} aria-label={`View issue and affected pages for ${r.ruleCode}`}>View</Link> },
          ]}
        />
      );
  }
}

interface TabsProps extends TabProps {
  active: CqTab;
  onSelect: (tab: CqTab) => void;
  summary: CqSummary;
}

/** ARIA tablist (arrow, Home and End keys). Switching tabs only changes the `tab` query value; website and audit are kept. */
export function ContentQualityTabs({ active, onSelect, summary, ...p }: TabsProps) {
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});
  const onKeyDown = (e: KeyboardEvent) => {
    const i = CQ_TABS.findIndex((t) => t.key === active);
    let next = -1;
    if (e.key === 'ArrowRight') next = (i + 1) % CQ_TABS.length;
    else if (e.key === 'ArrowLeft') next = (i - 1 + CQ_TABS.length) % CQ_TABS.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = CQ_TABS.length - 1;
    if (next < 0) return;
    e.preventDefault();
    onSelect(CQ_TABS[next].key);
    refs.current[CQ_TABS[next].key]?.focus();
  };

  return (
    <div className="so-pf-tabs-card">
      <div className="so-pf-tabs" role="tablist" aria-label="Content quality" onKeyDown={onKeyDown}>
        {CQ_TABS.map((t) => (
          <button
            key={t.key}
            ref={(el) => { refs.current[t.key] = el; }}
            type="button"
            role="tab"
            id={`cq-tab-${t.key}`}
            aria-selected={t.key === active}
            aria-controls="cq-tabpanel"
            tabIndex={t.key === active ? 0 : -1}
            className="so-pf-tab"
            onClick={() => onSelect(t.key)}
          >
            {t.label} ({formatNumber(summary.tabCounts[t.key])})
          </button>
        ))}
      </div>
      <div className="so-pf-tabpanel" role="tabpanel" id="cq-tabpanel" aria-labelledby={`cq-tab-${active}`}>
        {/* key = tab: each tab gets fresh request state, so one tab's rows are never drawn with another tab's columns. */}
        <TabPanel key={active} tab={active} summary={summary} {...p} />
      </div>
    </div>
  );
}
