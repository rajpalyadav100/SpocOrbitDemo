import { useRef, type KeyboardEvent, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { ArrowRight, Copy, Eye } from '../../../components/icons';
import { showToast } from '../../../components/Toast';
import { listImages, listInternalLinks, listLinksImagesIssues } from '../../../api/linksImagesApi';
import type { UserRole } from '../../../types';
import type { LiImageRow, LiIssue, LiLinkRow, LiListParams, LiSeverity, LiSummary, LiTabKey } from '../../../types/linksImages';
import { copyText } from '../../fixes/lib/code';
import { formatDateTime, formatNumber, pagePath } from '../lib';
import type { TabProps } from '../pageFacts/Controls';
import { pageDetailPath, safeHttpUrl } from '../pageFacts/lib';
import { Chip, Clip, MdTable, UrlCell, type FilterDef } from '../metadata/MdTable';
import { kindLabel, severityClass } from '../metadata/lib';
import { IssueRowActions } from './IssueRowActions';
import {
  ALT_STATUSES, HTTP_CLASSES, IMAGE_CATEGORY, IMAGE_FORMATS, IMAGE_ISSUES, IMAGE_RULES, ISSUE_STATUSES, LINK_CATEGORY, LINK_RULES, LINK_TYPES, LI_TABS,
  REDIRECT_OPTIONS, SEVERITIES, VALIDATION_STATUSES, canChangeStatus, dimensionsText, filtersFromUrl, fixTaskPath, formatBytes, issueDetailPath, statusLabel,
} from './lib';
import type { IssueStatusApi } from './useIssueStatus';

// DG-ON-007: the four tabs. Only the active tab is mounted, so only its dataset is requested.

/** "NotChecked" reads "Not Checked" in lists and chips; the value sent to the API is unchanged. */
const opts = (values: ReadonlyArray<string>) => values.map((v) => ({ value: v, label: kindLabel(v) }));
const StatusChip = ({ value }: { value: string | null | undefined }) => <Chip value={value} label={value ? kindLabel(value) : undefined} />;
const dash = (): ReactNode => <span className="so-text-muted" aria-label="Not available">—</span>;
const Sev = ({ value }: { value: LiSeverity }) => <span className={severityClass(value)}>{value}</span>;

/** Copy button for a complete URL. */
function CopyUrl({ url }: { url: string }) {
  const copy = async () => showToast((await copyText(url)) === 'copied' ? 'URL copied' : 'Copy is not available in this browser');
  return <button type="button" className="so-pf__icon-link" aria-label={`Copy URL ${url}`} onClick={() => void copy()}><Copy size={14} /></button>;
}

/** A crawled page opens its Page Facts detail; a URL with no crawl record (or an image) opens in a new tab. Both can be copied. */
export function UrlLink({ url, pageId, websiteId, auditId }: { url: string; pageId?: string | null; websiteId: string; auditId: string }) {
  if (pageId) return <UrlCell to={pageDetailPath(pageId, websiteId, auditId)} url={url} path={pagePath(url)} />;
  const href = safeHttpUrl(url);
  return (
    <span className="so-md__url">
      {href ? <a href={href} target="_blank" rel="noopener noreferrer" title={url}>{pagePath(url)}</a> : <span title={url}>{url}</span>}
      <CopyUrl url={url} />
    </span>
  );
}

/** Eye-style action: the page's detail when it was crawled, else the URL in a new tab. */
function PageAction({ url, pageId, label, websiteId, auditId, next }: { url: string; pageId?: string | null; label: string; websiteId: string; auditId: string; next?: boolean }) {
  const Icon = next ? ArrowRight : Eye;
  if (pageId) return <Link to={pageDetailPath(pageId, websiteId, auditId)} className="so-pf__icon-link" aria-label={label} title={label}><Icon size={16} /></Link>;
  const href = safeHttpUrl(url);
  return href ? <a href={href} target="_blank" rel="noopener noreferrer" className="so-pf__icon-link" aria-label={`${label} (opens in a new tab)`} title={label}><Icon size={16} /></a> : null;
}

interface PanelProps extends TabProps {
  tab: LiTabKey;
  roles: ReadonlyArray<UserRole>;
  status: IssueStatusApi;
  /** Bumped after a status change so the table reloads from the backend. */
  tableVersion: number;
}

function TabPanel({ tab, roles, status, tableVersion, websiteId, auditId, params, update }: PanelProps) {
  const scope = `${websiteId}|${auditId}|${tableVersion}`;
  const listFilters = filtersFromUrl(tab, params);
  const canWrite = canChangeStatus(roles);
  // Back from a detail page returns to this exact tab, filters and page.
  const from = params.toString();
  const detail = (id: string) => issueDetailPath(id, websiteId, auditId, from);
  const base = { scope, params, update };

  const issueColumns = (rowLabel: string) => [
    { header: 'Rule Code', cell: (r: LiIssue) => <Link to={detail(r.id)}>{r.ruleCode}</Link> },
    { header: 'Rule Name', cell: (r: LiIssue) => r.ruleName },
    { header: 'Category', cell: (r: LiIssue) => r.category },
    { header: 'Severity', cell: (r: LiIssue) => <Sev value={r.severity} /> },
    { header: 'Affected Pages', cell: (r: LiIssue) => formatNumber(r.affectedPages) },
    { header: 'Status', cell: (r: LiIssue) => <Chip value={r.status} label={statusLabel(r.status)} /> }, // GAP-10: Fixed reads as unverified
    { header: 'Example / Evidence', cell: (r: LiIssue) => <Clip text={r.sampleEvidence} /> },
    { header: 'Recommendation', cell: (r: LiIssue) => <Clip text={r.recommendation} /> },
    {
      header: 'Actions',
      cell: (r: LiIssue) => (
        <span className="so-pf__actions">
          <Link to={detail(r.id)} className="so-pf__icon-link" aria-label={`View ${rowLabel} ${r.ruleCode} details`} title="View details"><Eye size={16} /></Link>
          <IssueRowActions issue={r} detailTo={detail(r.id)} fixTo={fixTaskPath(r, websiteId, auditId)} canWrite={canWrite}
            busy={status.busyId === r.id} onChange={(s) => void status.change(r.id, s)} />
        </span>
      ),
    },
  ];

  const issueFilters = (type: 'Link' | 'Image'): FilterDef[] => [
    { param: 'status', label: 'Status', options: ISSUE_STATUSES.map((v) => ({ value: v, label: statusLabel(v) })) },
    { param: 'severity', label: 'Severity', options: opts(SEVERITIES) },
    { param: 'category', label: 'Category', options: opts([type === 'Link' ? LINK_CATEGORY : IMAGE_CATEGORY]) },
    { param: 'rule', label: 'Rule', options: type === 'Link' ? LINK_RULES : IMAGE_RULES },
  ];

  switch (tab) {
    case 'link-issues':
      return (
        <MdTable<LiIssue, LiListParams>
          {...base} name="Link issues" noun="issues" searchLabel="Search link issues" searchPlaceholder="Search by URL, rule or keyword..."
          emptyTitle="No link issues found" emptyText="This audit has no internal link findings."
          listFilters={listFilters} filters={issueFilters('Link')} rowKey={(r) => r.id}
          load={(p, signal) => listLinksImagesIssues(websiteId, auditId, p, signal)} columns={issueColumns('link issue')}
        />
      );
    case 'image-issues':
      return (
        <MdTable<LiIssue, LiListParams>
          {...base} name="Image issues" noun="issues" searchLabel="Search image issues" searchPlaceholder="Search by image URL, referring page or rule..."
          emptyTitle="No image issues found" emptyText="This audit has no image findings."
          listFilters={listFilters} filters={issueFilters('Image')} rowKey={(r) => r.id}
          load={(p, signal) => listLinksImagesIssues(websiteId, auditId, p, signal)} columns={issueColumns('image issue')}
        />
      );
    case 'internal-links':
      return (
        <MdTable<LiLinkRow, LiListParams>
          {...base} name="Internal links" noun="links" searchLabel="Search internal links" searchPlaceholder="Search source URL, target URL or anchor text..."
          emptyTitle="No internal links found" emptyText="This audit has no internal link records."
          listFilters={listFilters} rowKey={(r) => r.id}
          filters={[
            { param: 'linkStatus', label: 'Link Status', options: HTTP_CLASSES },
            { param: 'redirect', label: 'Redirect', options: REDIRECT_OPTIONS },
            { param: 'linkType', label: 'Link Type', options: opts(LINK_TYPES) },
          ]}
          load={(p, signal) => listInternalLinks(websiteId, auditId, p, signal)}
          columns={[
            { header: 'Source Page', cell: (r) => <UrlLink url={r.sourceUrl} pageId={r.sourcePageId} websiteId={websiteId} auditId={auditId} /> },
            { header: 'Target Page', cell: (r) => <UrlLink url={r.targetUrl} pageId={r.targetPageId} websiteId={websiteId} auditId={auditId} /> },
            { header: 'Anchor Text', cell: (r) => <Clip text={r.anchorText} max={200} /> },
            { header: 'Link Type', cell: (r) => r.linkType },
            { header: 'HTTP Status', cell: (r) => (r.httpStatusCode == null ? dash() : r.httpStatusCode) },
            {
              header: 'Redirect',
              cell: (r) => (r.isRedirect
                ? <span><Chip value="Redirecting" />{r.redirectHopCount ? ` ${r.redirectHopCount} hop${r.redirectHopCount === 1 ? '' : 's'}` : ''}{r.finalUrl && <> <Clip text={r.finalUrl} max={200} /></>}</span>
                : dash()),
            },
            { header: 'Last Checked', cell: (r) => formatDateTime(r.checkedAt) },
            {
              header: 'Actions',
              cell: (r) => (
                <span className="so-pf__actions">
                  <PageAction url={r.sourceUrl} pageId={r.sourcePageId} label={`View source page details for ${pagePath(r.sourceUrl)}`} websiteId={websiteId} auditId={auditId} />
                  <PageAction url={r.targetUrl} pageId={r.targetPageId} label={`View target page details for ${pagePath(r.targetUrl)}`} websiteId={websiteId} auditId={auditId} next />
                </span>
              ),
            },
          ]}
        />
      );
    case 'images':
      return (
        <MdTable<LiImageRow, LiListParams>
          {...base} name="Images" noun="images" searchLabel="Search images" searchPlaceholder="Search by image URL or referring page..."
          emptyTitle="No images found" emptyText="This audit has no extracted image records."
          listFilters={listFilters} rowKey={(r) => r.id}
          filters={[
            { param: 'alt', label: 'Alt Text', options: opts(ALT_STATUSES) },
            { param: 'format', label: 'Format', options: IMAGE_FORMATS },
            { param: 'validation', label: 'Validation', options: opts(VALIDATION_STATUSES) },
            { param: 'issue', label: 'Issue Category', options: IMAGE_ISSUES },
          ]}
          load={(p, signal) => listImages(websiteId, auditId, p, signal)}
          columns={[
            { header: 'Image URL', cell: (r) => <UrlLink url={r.imageUrl} websiteId={websiteId} auditId={auditId} /> },
            { header: 'Referring Page', cell: (r) => <UrlLink url={r.pageUrl} pageId={r.pageId} websiteId={websiteId} auditId={auditId} /> },
            { header: 'Alt Text', cell: (r) => (r.altText ? <Clip text={r.altText} max={200} /> : <StatusChip value={r.altStatus} />) },
            { header: 'Dimensions', cell: (r) => (r.naturalWidth != null ? dimensionsText(r.naturalWidth, r.naturalHeight) : dimensionsText(r.widthAttribute, r.heightAttribute)) },
            { header: 'File Size', cell: (r) => formatBytes(r.fileSizeBytes) },
            { header: 'Format', cell: (r) => r.format?.toUpperCase() ?? dash() },
            { header: 'Status', cell: (r) => <StatusChip value={r.validationStatus} /> },
            {
              header: 'Actions',
              cell: (r) => <PageAction url={r.pageUrl} pageId={r.pageId} label={`View referring page details for ${pagePath(r.pageUrl)}`} websiteId={websiteId} auditId={auditId} />,
            },
          ]}
        />
      );
  }
}

interface TabsProps extends TabProps {
  active: LiTabKey;
  onSelect: (tab: LiTabKey) => void;
  summary: LiSummary;
  roles: ReadonlyArray<UserRole>;
  status: IssueStatusApi;
  tableVersion: number;
}

/** ARIA tablist (arrow, Home and End keys). Switching tabs only changes the `tab` query value; website and audit are kept. */
export function LinksImagesTabs({ active, onSelect, summary, ...p }: TabsProps) {
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});
  const onKeyDown = (e: KeyboardEvent) => {
    const i = LI_TABS.findIndex((t) => t.key === active);
    let next = -1;
    if (e.key === 'ArrowRight') next = (i + 1) % LI_TABS.length;
    else if (e.key === 'ArrowLeft') next = (i - 1 + LI_TABS.length) % LI_TABS.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = LI_TABS.length - 1;
    if (next < 0) return;
    e.preventDefault();
    onSelect(LI_TABS[next].key);
    refs.current[LI_TABS[next].key]?.focus();
  };

  return (
    <div className="so-pf-tabs-card">
      <div className="so-pf-tabs" role="tablist" aria-label="Links and images" onKeyDown={onKeyDown}>
        {LI_TABS.map((t) => (
          <button
            key={t.key}
            ref={(el) => { refs.current[t.key] = el; }}
            type="button"
            role="tab"
            id={`li-tab-${t.key}`}
            aria-selected={t.key === active}
            aria-controls="li-tabpanel"
            tabIndex={t.key === active ? 0 : -1}
            className="so-pf-tab"
            onClick={() => onSelect(t.key)}
          >
            {t.label} ({formatNumber(summary.tabCounts[t.count])})
          </button>
        ))}
      </div>
      <div className="so-pf-tabpanel" role="tabpanel" id="li-tabpanel" aria-labelledby={`li-tab-${active}`}>
        {/* key = tab: each tab gets fresh request state, so one tab's rows are never drawn with another tab's columns. */}
        <TabPanel key={active} tab={active} {...p} />
      </div>
    </div>
  );
}
