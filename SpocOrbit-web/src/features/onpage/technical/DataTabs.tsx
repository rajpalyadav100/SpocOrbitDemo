import { useCallback, useRef, useState, type KeyboardEvent, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { useAppSelector } from '../../../app/hooks';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Eye } from '../../../components/icons';
import {
  listCanonicals, listIndexability, listRedirects, listResponseHeaders, listRobots, listTechnicalFindings, updateTechnicalFindingStatus,
} from '../../../api/technicalSeoApi';
import type { PagedResult } from '../../../types';
import type {
  CanonicalRow, IndexabilityRow, RedirectRow, ResponseHeaderRow, RobotsRow, TechnicalFinding, TechnicalListParams,
} from '../../../types/technicalSeo';
import { formatNumber, pagePath } from '../lib';
import { FactsPagination, FilterSelect, SearchBox, Trunc, pageNumber, type TabProps } from '../pageFacts/Controls';
import { useRequest } from '../pageFacts/hooks';
import { nextSort, pageDetailPath, sortDirection } from '../pageFacts/lib';
import { canChangeStatus, statusLabel } from '../linksImages/lib';
import { IssueRowActions } from '../linksImages/IssueRowActions';
import { useIssueStatus } from '../linksImages/useIssueStatus';
import { TECH_PAGE_SIZE, TECH_TABS, formatBytes, techTabFilters, toRuleSort, type TechFilter, type TechTab } from './lib';

// DG-ON-004: the six Technical SEO tabs. One generic server-side table (search, filters, sort, pagination, all in the URL)
// is configured per tab; only the active tab loads its data.

interface Column<T> {
  header: string;
  /** URL sort key; the column is sortable only when the backend supports it. */
  sortKey?: string;
  cell: (row: T, rowNumber: number) => ReactNode;
}

interface DataTabProps<T> extends TabProps {
  name: string;
  noun: string;
  searchLabel: string;
  searchPlaceholder: string;
  emptyTitle: string;
  emptyText: string;
  note?: string;
  filters: TechFilter[];
  columns: Column<T>[];
  rowKey: (row: T) => string;
  load: (websiteId: string, auditId: string, p: TechnicalListParams) => Promise<PagedResult<T>>;
  /** GAP-24: a change reloads the current page (used after a status change). */
  refreshKey?: number;
}

const allOr = (label: string, options: ReadonlyArray<string>) => [{ value: '', label }, ...options.map((o) => ({ value: o, label: o }))];

function SortHeader({ label, field, sort, onSort }: { label: string; field: string; sort: string | undefined; onSort: (f: string) => void }) {
  return (
    <th scope="col" aria-sort={sortDirection(sort, field)}>
      <button type="button" className="so-a11y-sortbtn" onClick={() => onSort(field)}>{label}</button>
    </th>
  );
}

function DataTab<T>({ websiteId, auditId, params, update, name, noun, searchLabel, searchPlaceholder, emptyTitle, emptyText, note, filters, columns, rowKey, load, refreshKey = 0 }: DataTabProps<T>) {
  const page = pageNumber(params);
  const q = params.get('q') ?? '';
  const sort = params.get('sort') ?? undefined;
  // Filter values are checked against the allowed options; anything else in the URL is ignored.
  const values = Object.fromEntries(filters.map((f) => [f.param, f.options.find((o) => o === params.get(f.param)) ?? '']));
  const filtered = !!(q || Object.values(values).some(Boolean));

  const list = useRequest(
    `${name}|${websiteId}|${auditId}|${page}|${q}|${Object.values(values).join(',')}|${sort ?? ''}|${refreshKey}`,
    () => load(websiteId, auditId, {
      pageNumber: page, pageSize: TECH_PAGE_SIZE, search: q, status: values.status, severity: values.severity, category: values.category, ...toRuleSort(sort),
    }),
    true,
  );
  const onSearch = useCallback((v: string) => update({ q: v || undefined, page: undefined }), [update]);
  const data = list.data;

  return (
    <div>
      {note && <p className="so-text-muted so-small so-tech__tab-note">{note}</p>}
      <div className="so-pf__controls">
        <SearchBox value={q} label={searchLabel} placeholder={searchPlaceholder} onSearch={onSearch} />
        {filters.map((f) => (
          <FilterSelect key={f.param} label={f.label} value={values[f.param]} options={allOr('All', f.options)} onChange={(v) => update({ [f.param]: v || undefined, page: undefined })} />
        ))}
        {data && data.totalCount > 0 && (
          <FactsPagination page={data.page} pageSize={data.pageSize} totalCount={data.totalCount} noun={noun} onPage={(n) => update({ page: n > 1 ? String(n) : undefined })} />
        )}
      </div>

      {list.error && <Alert variant="error">{list.error} <Button type="button" onClick={() => list.reload()}>Retry</Button></Alert>}
      {list.loading && !data && <div className="so-skeleton so-pf__skeleton" role="status" aria-label={`Loading ${noun}`} />}

      {data && data.items.length === 0 && (
        <div className="so-empty">
          <div className="so-empty__title">{filtered ? 'No records match your filters' : emptyTitle}</div>
          <div className="so-text-muted">{filtered ? 'Change the search or filters to see more records.' : emptyText}</div>
        </div>
      )}

      {data && data.items.length > 0 && (
        <div className="so-table-scroll" aria-busy={list.loading}>
          <table className="so-table so-pf__table" aria-label={name}>
            <thead>
              <tr>
                <th scope="col">#</th>
                {columns.map((c) => c.sortKey
                  ? <SortHeader key={c.header} label={c.header} field={c.sortKey} sort={sort} onSort={(f) => update({ sort: nextSort(sort, f), page: undefined })} />
                  : <th key={c.header} scope="col">{c.header}</th>)}
              </tr>
            </thead>
            <tbody>
              {data.items.map((r, i) => (
                <tr key={rowKey(r)}>
                  <td>{(page - 1) * TECH_PAGE_SIZE + i + 1}</td>
                  {columns.map((c) => <td key={c.header}>{c.cell(r, i)}</td>)}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

/** Severity and status are always words, never colour alone. */
// "Robots.txt blocked" -> "robots-txt-blocked" so the label is a valid class modifier. A missing value renders a dash.
const slug = (v: string) => v.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');
const Sev = ({ value }: { value: string | null | undefined }) =>
  value ? <span className={`so-badge so-sev--${slug(value)}`}>{value}</span> : <span className="so-text-muted" aria-label="Not available">—</span>;
const Chip = ({ value }: { value: string | null | undefined }) =>
  value ? <span className={`so-tech__chip so-tech__chip--${slug(value)}`}>{value}</span> : <span className="so-text-muted" aria-label="Not available">—</span>;
const dash = (v: string | null | undefined) => (v ? v : <span className="so-text-muted" aria-label="Not available">—</span>);
const pathOf = (v: string | null) => (v ? <span title={v}>{pagePath(v)}</span> : dash(null));

/**
 * GAP-24: the rule results with the shared GAP-18 status actions in the row menu (unified status for the rule across the website, or Ignore This Run for
 * this audit). The list reloads after a change, so the Status column shows what the backend stored.
 */
function FindingsTab({ categories, ...p }: TabProps & { categories: string[] }) {
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const canWrite = canChangeStatus(roles ?? []);
  const [refreshKey, setRefreshKey] = useState(0);
  const onDone = useCallback(() => setRefreshKey((k) => k + 1), []);
  const statusApi = useIssueStatus(p.websiteId, p.auditId, onDone, updateTechnicalFindingStatus);
  const fixTo = (ruleCode: string) => `/fix-center/rules/${encodeURIComponent(ruleCode)}`;

  return (
    <>
      {statusApi.message && <Alert variant={statusApi.message.kind === 'success' ? 'success' : 'error'}>{statusApi.message.text}</Alert>}
      <DataTab<TechnicalFinding>
        {...p} name="Technical SEO rule results" noun="rules" searchLabel="Search rules" searchPlaceholder="Search rule code, name or issue..."
        emptyTitle="No technical issues found" emptyText="This audit has no technical SEO findings."
        filters={techTabFilters('rules', categories)}
        rowKey={(r) => r.ruleCode}
        load={listTechnicalFindings}
        refreshKey={refreshKey}
        columns={[
          { header: 'Rule Code', sortKey: 'ruleCode', cell: (r) => r.ruleCode },
          { header: 'Rule Name', cell: (r) => r.ruleName },
          { header: 'Category', sortKey: 'category', cell: (r) => r.category },
          { header: 'Severity', sortKey: 'severity', cell: (r) => <Sev value={r.severity} /> },
          { header: 'Affected Pages', sortKey: 'affectedPages', cell: (r) => formatNumber(r.affectedPages) },
          { header: 'Status', cell: (r) => statusLabel(r.status) },
          { header: 'Evidence (Example)', cell: (r) => <Trunc text={r.evidence} max={240} /> },
          { header: 'Recommendation', cell: (r) => <Trunc text={r.recommendation} max={240} /> },
          {
            header: 'Actions',
            cell: (r) => (
              <span className="d-inline-flex align-items-center gap-1">
                <Link to={fixTo(r.ruleCode)} className="so-pf__icon-link" aria-label={`View ${r.ruleCode} in Fix Center`}><Eye size={16} /></Link>
                <IssueRowActions issue={r} fixTo={fixTo(r.ruleCode)} canWrite={canWrite} busy={statusApi.busyId === r.id}
                  onChange={(s) => void statusApi.change(r.id, s)} />
              </span>
            ),
          },
        ]}
      />
    </>
  );
}

/** `categories` are the category names from the audit summary; they are the Category filter's options. */
export function TechnicalTabPanel({ tab, categories, ...p }: TabProps & { tab: TechTab; categories: string[] }) {
  const detail = (id: string) => pageDetailPath(id, p.websiteId, p.auditId);
  const pageLink = (id: string, url: string) => <Link to={detail(id)} title={url}>{pagePath(url)}</Link>;
  const viewLink = (id: string, url: string) => (
    <Link to={detail(id)} className="so-pf__icon-link" aria-label={`View details for ${pagePath(url)}`}><Eye size={16} /></Link>
  );

  switch (tab) {
    case 'rules':
      return <FindingsTab {...p} categories={categories} />;
    case 'indexability':
      return (
        <DataTab<IndexabilityRow>
          {...p} name="Indexability" noun="pages" searchLabel="Search pages" searchPlaceholder="Search page URL..."
          emptyTitle="No pages to show" emptyText="This audit has no indexability results."
          filters={techTabFilters(tab, categories)}
          rowKey={(r) => r.crawlPageId}
          load={listIndexability}
          columns={[
            { header: 'Page URL', cell: (r) => pageLink(r.crawlPageId, r.url) },
            { header: 'Indexability', cell: (r) => <Chip value={r.indexability} /> },
            { header: 'Robots', cell: (r) => dash(r.robots) },
            { header: 'Canonical', cell: (r) => pathOf(r.canonical) },
            { header: 'Status Code', cell: (r) => r.statusCode ?? dash(null) },
            { header: 'Actions', cell: (r) => viewLink(r.crawlPageId, r.url) },
          ]}
        />
      );
    case 'canonicals':
      return (
        <DataTab<CanonicalRow>
          {...p} name="Canonicals" noun="pages" searchLabel="Search pages" searchPlaceholder="Search page URL..."
          emptyTitle="No canonical data" emptyText="This audit has no canonical results."
          filters={techTabFilters(tab, categories)}
          rowKey={(r) => r.crawlPageId}
          load={listCanonicals}
          columns={[
            { header: 'Page URL', cell: (r) => pageLink(r.crawlPageId, r.url) },
            { header: 'Canonical URL', cell: (r) => pathOf(r.canonicalUrl) },
            { header: 'Status', cell: (r) => <Chip value={r.status} /> },
            { header: 'Issue', cell: (r) => dash(r.issue) },
          ]}
        />
      );
    case 'redirects':
      return (
        <DataTab<RedirectRow>
          {...p} name="Redirects" noun="redirects" searchLabel="Search redirects" searchPlaceholder="Search source or target URL..."
          emptyTitle="No redirects found" emptyText="This audit has no redirects."
          filters={techTabFilters(tab, categories)}
          rowKey={(r) => `${r.sourceUrl}|${r.targetUrl ?? ''}`}
          load={listRedirects}
          columns={[
            { header: 'Source URL', cell: (r) => pathOf(r.sourceUrl) },
            { header: 'Target URL', cell: (r) => pathOf(r.targetUrl) },
            { header: 'Type', cell: (r) => r.redirectType ?? dash(null) },
            { header: 'Status', cell: (r) => <Chip value={r.status} /> },
          ]}
        />
      );
    case 'robots':
      return (
        <DataTab<RobotsRow>
          {...p} name="Robots" noun="pages" searchLabel="Search pages" searchPlaceholder="Search page URL..."
          note="Page-level directives only (robots meta and X-Robots-Tag). Pages that robots.txt stops crawlers from fetching are crawl restrictions, reported in Crawl & Discovery, and are not listed here."
          emptyTitle="No robots directives" emptyText="This audit has no page-level robots results."
          filters={techTabFilters(tab, categories)}
          rowKey={(r) => r.crawlPageId}
          load={listRobots}
          columns={[
            { header: 'Page URL', cell: (r) => pageLink(r.crawlPageId, r.url) },
            { header: 'Robots Meta', cell: (r) => dash(r.robotsMeta) },
            { header: 'X-Robots-Tag', cell: (r) => dash(r.xRobotsTag) },
            { header: 'Status', cell: (r) => <Chip value={r.status} /> },
          ]}
        />
      );
    case 'headers':
      return (
        <DataTab<ResponseHeaderRow>
          {...p} name="Response and headers" noun="pages" searchLabel="Search pages" searchPlaceholder="Search page URL..."
          emptyTitle="No response data" emptyText="This audit has no response metadata."
          filters={techTabFilters(tab, categories)}
          rowKey={(r) => r.crawlPageId}
          load={listResponseHeaders}
          columns={[
            { header: 'Page URL', cell: (r) => pageLink(r.crawlPageId, r.url) },
            { header: 'Status Code', cell: (r) => r.statusCode ?? dash(null) },
            { header: 'Content Type', cell: (r) => dash(r.contentType) },
            { header: 'Content Length', cell: (r) => formatBytes(r.contentLength) },
            { header: 'Cache-Control', cell: (r) => <Trunc text={r.cacheControl} max={220} /> },
            { header: 'Actions', cell: (r) => viewLink(r.crawlPageId, r.url) },
          ]}
        />
      );
  }
}

interface TabsProps extends TabProps {
  active: TechTab;
  onSelect: (tab: TechTab) => void;
  /** Number of rules evaluated, shown in the first tab's label. */
  rulesCount: number | null;
  categories: string[];
}

/** ARIA tablist (arrow, Home and End keys). Switching tabs only changes the `tab` query value; it never leaves the module. */
export function TechnicalTabs({ active, onSelect, rulesCount, ...p }: TabsProps) {
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});
  const onKeyDown = (e: KeyboardEvent) => {
    const i = TECH_TABS.findIndex((t) => t.key === active);
    let next = -1;
    if (e.key === 'ArrowRight') next = (i + 1) % TECH_TABS.length;
    else if (e.key === 'ArrowLeft') next = (i - 1 + TECH_TABS.length) % TECH_TABS.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = TECH_TABS.length - 1;
    if (next < 0) return;
    e.preventDefault();
    onSelect(TECH_TABS[next].key);
    refs.current[TECH_TABS[next].key]?.focus();
  };

  return (
    <div className="so-pf-tabs-card">
      <div className="so-pf-tabs" role="tablist" aria-label="Technical SEO results" onKeyDown={onKeyDown}>
        {TECH_TABS.map((t) => {
          const selected = t.key === active;
          return (
            <button
              key={t.key}
              ref={(el) => { refs.current[t.key] = el; }}
              type="button"
              role="tab"
              id={`tech-tab-${t.key}`}
              aria-selected={selected}
              aria-controls="tech-tabpanel"
              tabIndex={selected ? 0 : -1}
              className="so-pf-tab"
              onClick={() => onSelect(t.key)}
            >
              {t.label}{t.key === 'rules' && rulesCount !== null ? ` (${rulesCount})` : ''}
            </button>
          );
        })}
      </div>
      <div className="so-pf-tabpanel" role="tabpanel" id="tech-tabpanel" aria-labelledby={`tech-tab-${active}`}>
        {/* key = tab: each tab gets fresh request state, so one tab's rows are never drawn with another tab's columns. */}
        <TechnicalTabPanel key={active} tab={active} {...p} />
      </div>
    </div>
  );
}
