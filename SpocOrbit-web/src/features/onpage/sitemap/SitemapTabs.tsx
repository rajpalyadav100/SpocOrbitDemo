import { useRef, type KeyboardEvent, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { ExternalLink, Eye } from '../../../components/icons';
import { listSitemapIssues, listSitemapUrls, listSitemaps } from '../../../api/sitemapApi';
import type { SmIssue, SmListParams, SmSitemap, SmSummary, SmTabKey, SmUrl } from '../../../types/sitemap';
import { formatDateTime, formatNumber, pagePath } from '../lib';
import { FilterSelect, type TabProps } from '../pageFacts/Controls';
import { safeHttpUrl } from '../pageFacts/lib';
import { Chip, Clip, MdTable, type FilterDef } from '../metadata/MdTable';
import { formatBytes } from '../linksImages/lib';
import { severityClass } from '../metadata/lib';
import { ActionMenu, type MenuItem } from './ActionMenu';
import {
  CANONICAL_VALUES, CRAWL_OPTIONS, DISCOVERY_SOURCES, INDEXABILITY_VALUES, SEVERITIES, SITEMAP_STATUSES, SITEMAP_TYPES, SM_RULES, SM_TABS, URL_STATUSES,
  chosenSitemap, filtersFromUrl, issueDetailPath, sitemapDetailPath, stateLabel,
} from './lib';

// FE-ON-008: the four dashboard tabs. Only the active tab is mounted, so only its dataset is requested.

const opts = (values: ReadonlyArray<string>) => values.map((v) => ({ value: v, label: stateLabel(v) }));
/** Text plus colour, so a state is never colour alone. Missing / unavailable / not-yet-processed values read differently from failures. */
export const StateChip = ({ value }: { value: string | null | undefined }) => <Chip value={value} label={value ? stateLabel(value) : undefined} />;
const dash = (): ReactNode => <span className="so-text-muted" aria-label="Not available">—</span>;

/** A sitemap or page URL, opened in a new tab (a URL must be http(s) to become a link). */
export function ExternalUrl({ url, short }: { url: string; short?: boolean }) {
  const href = safeHttpUrl(url);
  return href
    ? <a href={href} target="_blank" rel="noopener noreferrer" title={url}>{short ? pagePath(url) : url}<ExternalLink size={12} /><span className="visually-hidden"> (opens in a new tab)</span></a>
    : <span title={url}>{url}</span>;
}

/** The backend sends no crawl page id, so a sitemap URL opens in a new tab rather than in Page Facts. */
function UrlActions({ url }: { url: string }) {
  const href = safeHttpUrl(url);
  if (!href) return dash();
  return (
    <span className="so-pf__actions">
      <a href={href} target="_blank" rel="noopener noreferrer" className="so-pf__icon-link" aria-label={`Open ${pagePath(url)} (opens in a new tab)`} title="Open URL"><Eye size={16} /></a>
      <ActionMenu label={pagePath(url)} items={[{ label: 'Open URL in new tab', href }]} />
    </span>
  );
}

const crawlText = (v: boolean | null | undefined) => (v == null ? 'Unavailable' : v ? 'Discovered' : 'NotDiscovered');

interface UrlsTableProps extends TabProps {
  sitemapId: string;
  scope: string;
  /** `urls` = Sitemap URLs grid, `indexability` = the Indexability grid; both read the same endpoint. */
  mode: 'urls' | 'indexability';
}

/** Per-sitemap URL grids, shared by the dashboard tabs and the Sitemap Detail page's Sitemap URLs tab. */
export function SitemapUrlsTable({ websiteId, auditId, params, update, sitemapId, scope, mode }: UrlsTableProps) {
  const common = {
    scope: `${scope}|${sitemapId}`, params, update, rowKey: (r: SmUrl) => r.id,
    load: (p: SmListParams, signal?: AbortSignal) => listSitemapUrls(websiteId, auditId, sitemapId, p, signal),
  };
  if (mode === 'indexability') {
    return (
      <MdTable<SmUrl, SmListParams>
        {...common} name="Sitemap indexability" noun="URLs" searchLabel="Search indexability" searchPlaceholder="Search by URL..."
        emptyTitle="No indexability records" emptyText="This sitemap lists no URLs."
        listFilters={filtersFromUrl('indexability', params)}
        filters={[
          { param: 'indexability', label: 'Indexability', options: opts(INDEXABILITY_VALUES) },
          { param: 'canonical', label: 'Canonical Match', options: opts(CANONICAL_VALUES) },
          { param: 'crawl', label: 'Crawl Discovery', options: [...CRAWL_OPTIONS] },
        ]}
        columns={[
          { header: 'Sitemap URL', cell: (r) => <ExternalUrl url={r.url} short /> },
          { header: 'HTTP Status', cell: (r) => (r.crawlStatusCode == null ? <span className="so-text-muted">Not crawled</span> : r.crawlStatusCode) },
          { header: 'Indexability', cell: (r) => <StateChip value={r.indexabilityStatus} /> },
          { header: 'Canonical URL', cell: (r) => <Clip text={r.canonicalUrl} max={220} /> },
          { header: 'Canonical Match', cell: (r) => <StateChip value={r.canonicalMatchStatus ?? 'Unavailable'} /> },
          { header: 'Crawl Discovery', cell: (r) => <StateChip value={crawlText(r.isFoundInCrawl)} /> },
          { header: 'Related Issues', cell: (r) => formatNumber(r.issueCount) },
          { header: 'Actions', cell: (r) => <UrlActions url={r.url} /> },
        ]}
      />
    );
  }
  return (
    <MdTable<SmUrl, SmListParams>
      {...common} name="Sitemap URLs" noun="URLs" searchLabel="Search sitemap URLs" searchPlaceholder="Search by URL..."
      emptyTitle="No sitemap URLs found" emptyText="No URLs were extracted from this sitemap."
      listFilters={filtersFromUrl('urls', params)}
      filters={[
        { param: 'status', label: 'Status', options: opts(URL_STATUSES) },
        { param: 'indexability', label: 'Indexability', options: opts(INDEXABILITY_VALUES) },
        { param: 'canonical', label: 'Canonical Match', options: opts(CANONICAL_VALUES) },
      ]}
      columns={[
        { header: 'URL', cell: (r) => <ExternalUrl url={r.url} short /> },
        { header: 'Status', cell: (r) => <StateChip value={r.validationStatus} /> },
        { header: 'Indexability', cell: (r) => <StateChip value={r.indexabilityStatus} /> },
        { header: 'Canonical Match', cell: (r) => <StateChip value={r.canonicalMatchStatus ?? 'Unavailable'} /> },
        { header: 'Last Crawl', cell: (r) => (r.lastCrawledAt ? formatDateTime(r.lastCrawledAt) : <span className="so-text-muted">Not crawled</span>) },
        { header: 'Actions', cell: (r) => <UrlActions url={r.url} /> },
      ]}
    />
  );
}

interface PanelProps extends TabProps {
  tab: SmTabKey;
  sitemaps: SmSitemap[];
  /** Bumped after a new run so the table reloads from the backend. */
  tableVersion: number;
}

function TabPanel({ tab, sitemaps, tableVersion, websiteId, auditId, params, update }: PanelProps) {
  const scope = `${websiteId}|${auditId}|${tableVersion}`;
  const listFilters = filtersFromUrl(tab, params);
  // Back from a detail page returns to this exact tab, filters and page.
  const from = params.toString();
  const base = { scope, params, update };

  switch (tab) {
    case 'sitemaps':
      return (
        <MdTable<SmSitemap, SmListParams>
          {...base} name="Sitemaps" noun="sitemaps" searchLabel="Search sitemaps" searchPlaceholder="Search by sitemap URL..."
          emptyTitle="No sitemaps discovered" emptyText="No sitemap was found for this website in this audit."
          listFilters={listFilters} rowKey={(r) => r.id}
          filters={[
            { param: 'status', label: 'Status', options: opts(SITEMAP_STATUSES) },
            { param: 'type', label: 'Type', options: opts(SITEMAP_TYPES) },
            { param: 'discovery', label: 'Discovery', options: opts(DISCOVERY_SOURCES) },
          ]}
          load={(p, signal) => listSitemaps(websiteId, auditId, p, signal)}
          columns={[
            { header: 'Sitemap URL', cell: (r) => <Link to={sitemapDetailPath(r.id, websiteId, auditId, from)} title={r.sitemapUrl}>{r.sitemapUrl}</Link> },
            { header: 'Type', cell: (r) => stateLabel(r.sitemapType) },
            { header: 'URLs', cell: (r) => (r.sitemapType === 'SitemapIndex' ? dash() : formatNumber(r.urlCount)) },
            { header: 'Status', cell: (r) => <StateChip value={r.validationStatus} /> },
            { header: 'Last Modified', cell: (r) => (r.lastModified ? formatDateTime(r.lastModified) : dash()) },
            { header: 'Download Size', cell: (r) => (r.fileSizeBytes == null ? dash() : formatBytes(r.fileSizeBytes)) },
            {
              header: 'Actions',
              cell: (r) => {
                const href = safeHttpUrl(r.sitemapUrl);
                const items: MenuItem[] = [{ label: 'View details', to: sitemapDetailPath(r.id, websiteId, auditId, from) }, ...(href ? [{ label: 'Open sitemap URL', href }] : [])];
                return (
                  <span className="so-pf__actions">
                    <Link to={sitemapDetailPath(r.id, websiteId, auditId, from)} className="so-pf__icon-link" aria-label={`View sitemap ${r.sitemapUrl} details`} title="View details"><Eye size={16} /></Link>
                    <ActionMenu label={r.sitemapUrl} items={items} />
                  </span>
                );
              },
            },
          ]}
        />
      );
    case 'urls':
    case 'indexability': {
      const chosen = chosenSitemap(sitemaps, params.get('sitemap'));
      if (!chosen) return <div className="so-empty"><div className="so-empty__title">No sitemaps discovered</div></div>;
      return (
        <div>
          <div className="so-pf__controls">
            <FilterSelect label="Sitemap file" value={chosen.id} options={sitemaps.map((s) => ({ value: s.id, label: `${s.sitemapUrl} (${formatNumber(s.urlCount)})` }))}
              onChange={(v) => update({ sitemap: v, page: undefined })} />
          </div>
          {/* key = file: a new file resets the table state, so its rows are never drawn under the previous file's filters. */}
          <SitemapUrlsTable key={chosen.id} {...base} websiteId={websiteId} auditId={auditId} sitemapId={chosen.id} mode={tab} />
        </div>
      );
    }
    case 'issues': {
      const detail = (id: string) => issueDetailPath(id, websiteId, auditId, from);
      return (
        <MdTable<SmIssue, SmListParams>
          {...base} name="Sitemap issues" noun="issues" searchLabel="Search sitemap issues" searchPlaceholder="Search by URL, rule or keyword..."
          emptyTitle="No sitemap issues found" emptyText="No validation findings were reported for the sitemaps in this audit."
          listFilters={listFilters} rowKey={(r) => r.id}
          filters={[
            { param: 'severity', label: 'Severity', options: opts(SEVERITIES) },
            { param: 'rule', label: 'Rule', options: [...SM_RULES] } satisfies FilterDef,
          ]}
          load={(p, signal) => listSitemapIssues(websiteId, auditId, p, signal)}
          columns={[
            { header: 'Rule Code', cell: (r) => <Link to={detail(r.id)}>{r.ruleCode}</Link> },
            { header: 'Issue', cell: (r) => r.ruleName },
            { header: 'Severity', cell: (r) => <span className={severityClass(r.severity)}>{r.severity}</span> },
            { header: 'Affected URLs', cell: (r) => formatNumber(r.affectedUrls) },
            { header: 'Example / Evidence', cell: (r) => <Clip text={r.sampleEvidence} /> },
            {
              header: 'Actions',
              cell: (r) => (
                <span className="so-pf__actions">
                  <Link to={detail(r.id)} className="so-pf__icon-link" aria-label={`View sitemap issue ${r.ruleCode} details`} title="View detail"><Eye size={16} /></Link>
                  <ActionMenu label={r.ruleCode} items={[{ label: 'View detail', to: detail(r.id) }]} />
                </span>
              ),
            },
          ]}
        />
      );
    }
  }
}

interface TabsProps extends TabProps {
  active: SmTabKey;
  onSelect: (tab: SmTabKey) => void;
  summary: SmSummary;
  sitemaps: SmSitemap[];
  tableVersion: number;
}

/** ARIA tablist (arrow, Home and End keys). Switching tabs only changes the `tab` query value; website and audit are kept. */
export function SitemapTabs({ active, onSelect, summary, ...p }: TabsProps) {
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});
  const counts: Record<SmTabKey, number> = { sitemaps: summary.sitemapCount, urls: summary.totalSitemapUrls, issues: summary.issueCount, indexability: summary.totalSitemapUrls };
  const onKeyDown = (e: KeyboardEvent) => {
    const i = SM_TABS.findIndex((t) => t.key === active);
    let next = -1;
    if (e.key === 'ArrowRight') next = (i + 1) % SM_TABS.length;
    else if (e.key === 'ArrowLeft') next = (i - 1 + SM_TABS.length) % SM_TABS.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = SM_TABS.length - 1;
    if (next < 0) return;
    e.preventDefault();
    onSelect(SM_TABS[next].key);
    refs.current[SM_TABS[next].key]?.focus();
  };

  return (
    <div className="so-pf-tabs-card">
      <div className="so-pf-tabs" role="tablist" aria-label="Sitemaps" onKeyDown={onKeyDown}>
        {SM_TABS.map((t) => (
          <button
            key={t.key}
            ref={(el) => { refs.current[t.key] = el; }}
            type="button"
            role="tab"
            id={`sm-tab-${t.key}`}
            aria-selected={t.key === active}
            aria-controls="sm-tabpanel"
            tabIndex={t.key === active ? 0 : -1}
            className="so-pf-tab"
            onClick={() => onSelect(t.key)}
          >
            {t.label} ({formatNumber(counts[t.key])})
          </button>
        ))}
      </div>
      <div className="so-pf-tabpanel" role="tabpanel" id="sm-tabpanel" aria-labelledby={`sm-tab-${active}`}>
        {/* key = tab: each tab gets fresh request state, so one tab's rows are never drawn with another tab's columns. */}
        <TabPanel key={active} tab={active} {...p} />
      </div>
    </div>
  );
}
