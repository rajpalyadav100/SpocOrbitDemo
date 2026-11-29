import { useCallback, useRef, useState, type KeyboardEvent } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { ArrowLeft, CircleX, Eye, Info, Lightbulb, TriangleAlert } from '../../components/icons';
import { getCrawlHistory } from '../../api/crawlApi';
import { getLinksImagesIssue } from '../../api/linksImagesApi';
import type { UserRole } from '../../types';
import type { LiAffectedPage, LiIssueDetail, LiListParams } from '../../types/linksImages';
import { isGuid } from '../problems/lib/problemSearch';
import { LINKS_IMAGES_PATH, ONPAGE_PATH, formatDateTime, formatDateTimeLong, formatNumber, pagePath, withWebsite } from './lib';
import { useWebsiteData } from './hooks';
import { OnPageHeader } from './components/OnPageHeader';
import { RowActions } from './pageFacts/Controls';
import { useRequest } from './pageFacts/hooks';
import { auditLabel, pageDetailPath } from './pageFacts/lib';
import { Chip, Clip, MdTable } from './metadata/MdTable';
import { severityClass } from './metadata/lib';
import { Facts, dash } from './contentQuality/IssueDetailPanels';
import { Evidence, History, QuickActions, RuleDetails } from './linksImages/IssueDetailPanels';
import { UrlLink } from './linksImages/LinksImagesTabs';
import { AFFECTED_STATUSES, affectedFiltersFromUrl, backToIssuesPath, canChangeStatus, fixTaskPath, pageAffected, statusLabel } from './linksImages/lib';
import { useIssueStatus, type StatusChange } from './linksImages/useIssueStatus';

// DG-ON-007-FE: Action Detail for one link or image issue, opened from the Link Issues and Image Issues tables.
// The audit comes from the URL, so every panel shows that audit's snapshot.

const fetchAudits = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);
const NO_ROLES: ReadonlyArray<UserRole> = [];

type DetailTab = 'affected' | 'evidence' | 'rule' | 'history';
const DETAIL_TABS: ReadonlyArray<{ key: DetailTab; label: string }> = [
  { key: 'affected', label: 'Affected Pages' },
  { key: 'evidence', label: 'Example & Evidence' },
  { key: 'rule', label: 'Rule Details' },
  { key: 'history', label: 'History' },
];
const isDetailTab = (v: string | null): v is DetailTab => DETAIL_TABS.some((t) => t.key === v);
const SEV_ICON = { Error: CircleX, Warning: TriangleAlert, Info } as const;

type Update = (patch: Record<string, string | undefined>) => void;

interface AffectedProps {
  d: LiIssueDetail;
  websiteId: string;
  auditId: string;
  params: URLSearchParams;
  update: Update;
}

/**
 * The backend returns the first affected pages as one array (not paged), so search, the status-class filter and paging run on that array through
 * the same table. When the rule has more occurrences than were returned, the note says so. Design gap 5: anchor text (links), alt text (images)
 * and the referring page's fetch time are shown when the backend sends them; older audits have none.
 */
function AffectedPages({ d, websiteId, auditId, params, update }: AffectedProps) {
  const image = d.issue.type === 'Image';
  return (
    <div>
      <MdTable<LiAffectedPage, LiListParams>
        name="Affected pages" noun="pages" scope={`${websiteId}|${auditId}|${d.issue.id}`} params={params} update={update}
        searchLabel="Search affected pages" searchPlaceholder="Search by URL or keyword..." emptyTitle="No affected pages" emptyText="No pages are affected by this issue in this audit."
        listFilters={affectedFiltersFromUrl(params)}
        filters={[{ param: 'status', label: 'Status', options: AFFECTED_STATUSES }]}
        rowKey={(r) => `${r.crawlPageId}|${r.targetUrl ?? r.imageUrl ?? ''}|${r.evidence}`}
        load={async (p) => pageAffected(d.affectedPages, p)}
        columns={[
          { header: 'Page URL', cell: (r) => <UrlLink url={r.url} pageId={r.crawlPageId} websiteId={websiteId} auditId={auditId} /> },
          { header: image ? 'Image URL' : 'Broken Link (Target URL)', cell: (r) => <Clip text={r.imageUrl ?? r.targetUrl} max={260} /> },
          image
            ? { header: 'Alt Text', cell: (r) => (r.altText ? <Clip text={r.altText} max={160} /> : dash(null)) }
            : { header: 'Anchor Text', cell: (r) => (r.anchorText ? <Clip text={r.anchorText} max={160} /> : dash(null)) },
          { header: 'Status Code', cell: (r) => (r.httpStatus == null ? dash(null) : r.httpStatus) },
          { header: 'Final URL', cell: (r) => <Clip text={r.finalUrl} max={220} /> },
          { header: 'Evidence', cell: (r) => <Clip text={r.evidence} max={260} /> },
          { header: 'Last Crawled', cell: (r) => (r.lastCrawledAt ? formatDateTime(r.lastCrawledAt) : dash(null)) },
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
      {d.totalOccurrences > d.affectedPages.length && (
        <p className="so-text-muted so-small mt-2 mb-0">Showing the first {formatNumber(d.affectedPages.length)} of {formatNumber(d.totalOccurrences)} occurrences.</p>
      )}
    </div>
  );
}

interface BodyProps {
  d: LiIssueDetail;
  websiteId: string;
  auditId: string;
  params: URLSearchParams;
  update: Update;
  auditCode: (id: string) => string;
  roles: ReadonlyArray<UserRole>;
  busy: boolean;
  onStatus: (status: StatusChange) => void;
}

function Body({ d, websiteId, auditId, params, update, auditCode, roles, busy, onStatus }: BodyProps) {
  const i = d.issue;
  const tabParam = params.get('dtab');
  const tab: DetailTab = isDetailTab(tabParam) ? tabParam : 'affected';
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});
  const Icon = SEV_ICON[i.severity];

  const select = (t: DetailTab) => update({ dtab: t === 'affected' ? undefined : t, q: undefined, status: undefined, page: undefined, size: undefined });
  const onKeyDown = (e: KeyboardEvent) => {
    const n = DETAIL_TABS.findIndex((t) => t.key === tab);
    let next = -1;
    if (e.key === 'ArrowRight') next = (n + 1) % DETAIL_TABS.length;
    else if (e.key === 'ArrowLeft') next = (n - 1 + DETAIL_TABS.length) % DETAIL_TABS.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = DETAIL_TABS.length - 1;
    if (next < 0) return;
    e.preventDefault();
    select(DETAIL_TABS[next].key);
    refs.current[DETAIL_TABS[next].key]?.focus();
  };

  const canWrite = canChangeStatus(roles);
  const fixTo = fixTaskPath(i, websiteId, auditId);
  return (
    <div className="so-md__detail">
      <div className="so-md__detail-main">
        <Card>
          <div className="so-md__issue-head">
            <span className={`so-md__issue-icon so-md__issue-icon--${i.severity.toLowerCase()}`} aria-hidden="true"><Icon size={26} /></span>
            <div>
              <h3 className="so-md__issue-title">{i.ruleCode} — {i.ruleName}</h3>
              <p className="mb-1">{i.category} <span aria-hidden="true">•</span> <span className={severityClass(i.severity)}>{i.severity}</span></p>
            </div>
          </div>
          <p>{d.description}</p>
          <ul className="so-md__kpis" aria-label="Issue statistics">
            <li><span className="so-md__kpi-value">{formatNumber(i.affectedPages)}</span><span className="so-md__kpi-label">Affected Pages</span></li>
            <li><span className="so-md__kpi-value">{formatNumber(d.totalOccurrences)}</span><span className="so-md__kpi-label">Occurrences</span></li>
            <li><span className="so-md__kpi-value so-md__kpi-value--date">{formatDateTimeLong(i.firstDetectedAt)}</span><span className="so-md__kpi-label">First Detected</span></li>
            <li><span className="so-md__kpi-value so-md__kpi-value--date">{formatDateTimeLong(i.lastDetectedAt)}</span><span className="so-md__kpi-label">Last Detected</span></li>
          </ul>
        </Card>

        <div className="so-pf-tabs-card">
          <div className="so-pf-tabs" role="tablist" aria-label="Issue details" onKeyDown={onKeyDown}>
            {DETAIL_TABS.map((t) => (
              <button key={t.key} ref={(el) => { refs.current[t.key] = el; }} type="button" role="tab" id={`li-dtab-${t.key}`} aria-selected={t.key === tab}
                aria-controls="li-dtabpanel" tabIndex={t.key === tab ? 0 : -1} className="so-pf-tab" onClick={() => select(t.key)}>
                {t.label}{t.key === 'affected' ? ` (${formatNumber(i.affectedPages)})` : ''}
              </button>
            ))}
          </div>
          <div className="so-pf-tabpanel" role="tabpanel" id="li-dtabpanel" aria-labelledby={`li-dtab-${tab}`}>
            {tab === 'affected' && <AffectedPages key={`${auditId}|${i.id}`} d={d} websiteId={websiteId} auditId={auditId} params={params} update={update} />}
            {tab === 'evidence' && <Evidence d={d} />}
            {tab === 'rule' && <RuleDetails d={d} />}
            {tab === 'history' && <History issue={i} entries={d.history} auditCode={auditCode} />}
          </div>
        </div>
      </div>

      <aside className="so-md__detail-side" aria-label="Issue summary">
        <Card>
          <h3 className="so-card__title">Issue Summary</h3>
          <Facts
            rows={[
              ['Rule Code', i.ruleCode],
              ['Rule Name', i.ruleName],
              ['Category', i.category],
              ['Severity', <span key="s" className={severityClass(i.severity)}>{i.severity}</span>],
              ['Status', <Chip key="st" value={i.status} label={statusLabel(i.status)} />],
              ['Affected Pages', formatNumber(i.affectedPages)],
              ['Audit Run', <Link key="a" to={`${LINKS_IMAGES_PATH}?websiteId=${encodeURIComponent(websiteId)}&auditId=${encodeURIComponent(auditId)}`}>{auditCode(auditId)}</Link>],
              ['Rule Version', d.ruleVersion],
            ]}
          />
        </Card>
        <Card>
          <h3 className="so-card__title"><Info size={18} /> Example</h3>
          <p className="mb-0 so-pf__dd">{dash(d.example?.evidence ?? i.sampleEvidence)}</p>
        </Card>
        <Card>
          <h3 className="so-card__title"><Lightbulb size={18} /> Recommendation</h3>
          <p className="mb-1">{d.recommendation}</p>
          <p className="so-text-muted so-small mb-0">{d.recommendedAction}</p>
        </Card>
        <QuickActions issue={i} canWrite={canWrite} busy={busy} onStatus={onStatus} fixTo={fixTo} />
      </aside>
    </div>
  );
}

export function LinksImagesIssueDetailPage() {
  const { issueId } = useParams();
  const [params, setParams] = useSearchParams();
  const roles = useAppSelector((s) => s.auth.user?.roles) ?? NO_ROLES;
  const websiteId = params.get('websiteId') ?? undefined;
  const auditId = params.get('auditId') ?? undefined;
  const valid = !!issueId && isGuid(issueId) && !!auditId && isGuid(auditId) && isGuid(websiteId);

  const update = useCallback(
    (patch: Record<string, string | undefined>) =>
      setParams((prev) => {
        const next = new URLSearchParams(prev);
        for (const [k, v] of Object.entries(patch)) {
          if (v === undefined) next.delete(k);
          else next.set(k, v);
        }
        return next;
      }),
    [setParams],
  );

  // `version` reloads the detail and its affected pages after a successful status change.
  const [version, setVersion] = useState(0);
  const detail = useRequest(valid ? `${websiteId}|${auditId}|${issueId}|${version}` : null, (signal) => getLinksImagesIssue(websiteId!, auditId!, issueId!, signal));
  const audits = useWebsiteData(valid ? websiteId : undefined, fetchAudits);
  const runs = audits.data?.items ?? [];
  const auditCode = (id: string) => {
    const run = runs.find((r) => r.jobId.toLowerCase() === id.toLowerCase());
    return run ? auditLabel(run, runs).split(' (')[0] : id;
  };
  const back = backToIssuesPath(params);
  const d = detail.data;

  const onDone = useCallback(() => setVersion((v) => v + 1), []);
  const status = useIssueStatus(websiteId, auditId, onDone);

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li">
      <OnPageHeader
        websiteId={websiteId}
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Internal Link & Image Analysis', to: back },
          { label: 'Action Detail' },
        ]}
      />
      <p><Link to={back} className="so-md__back"><ArrowLeft size={16} /> Back to Internal Link &amp; Image Issues</Link></p>
      {!valid && <Alert variant="error">This issue link is incomplete. Return to Links &amp; Images and open the issue again.</Alert>}
      {status.message && <Alert variant={status.message.kind}>{status.message.text}</Alert>}
      {detail.loading && !d && <div className="so-skeleton" role="status" aria-label="Loading issue details" />}
      {detail.error && <Alert variant="error">{detail.error} <Button type="button" onClick={() => detail.reload()}>Retry</Button></Alert>}
      {d && websiteId && auditId && (
        <Body d={d} websiteId={websiteId} auditId={auditId} params={params} update={update} auditCode={auditCode} roles={roles}
          busy={status.busyId === d.issue.id} onStatus={(s) => void status.change(d.issue.id, s)} />
      )}
    </div>
  );
}
