import { useCallback, useRef, type KeyboardEvent } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { ArrowLeft, CircleX, Info, Lightbulb, TriangleAlert } from '../../components/icons';
import { getCrawlHistory } from '../../api/crawlApi';
import { getSitemapIssue, updateSitemapIssueStatus } from '../../api/sitemapApi';
import type { SmAffected, SmIssueDetail, SmListParams } from '../../types/sitemap';
import { isGuid } from '../problems/lib/problemSearch';
import { ONPAGE_PATH, SITEMAPS_PATH, formatDateTimeLong, formatNumber, withWebsite } from './lib';
import { useWebsiteData } from './hooks';
import { OnPageHeader } from './components/OnPageHeader';
import { useRequest } from './pageFacts/hooks';
import { auditLabel } from './pageFacts/lib';
import { Clip, MdTable } from './metadata/MdTable';
import { severityClass } from './metadata/lib';
import { Facts, dash } from './contentQuality/IssueDetailPanels';
import { canChangeStatus } from './linksImages/lib';
import { QuickActions } from './linksImages/IssueDetailPanels';
import { useIssueStatus } from './linksImages/useIssueStatus';
import { EvidencePanel, IssueHistoryTab, RuleDetailsTab } from './sitemap/IssueDetailPanels';
import { ExternalUrl } from './sitemap/SitemapTabs';
import { backToSitemapsPath, fixTaskPath, pageAffected } from './sitemap/lib';

// FE-ON-008: Sitemap Issue Detail, opened from the Issues tab. The audit comes from the URL, so every panel shows that audit's snapshot.

const fetchAudits = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);

type DetailTab = 'affected' | 'evidence' | 'rule' | 'history';
const DETAIL_TABS: ReadonlyArray<{ key: DetailTab; label: string }> = [
  { key: 'affected', label: 'Affected URLs' },
  { key: 'evidence', label: 'Example & Evidence' },
  { key: 'rule', label: 'Rule Details' },
  { key: 'history', label: 'History' },
];
const isDetailTab = (v: string | null): v is DetailTab => DETAIL_TABS.some((t) => t.key === v);
const SEV_ICON = { Error: CircleX, Warning: TriangleAlert, Info } as const;

type Update = (patch: Record<string, string | undefined>) => void;

interface BodyProps {
  d: SmIssueDetail;
  websiteId: string;
  auditId: string;
  params: URLSearchParams;
  update: Update;
  auditCode: (id: string) => string;
  canWrite: boolean;
  onStatusChanged: () => void;
}

/**
 * The backend returns the first affected URLs as one array (not paged), so search and paging run on that array through the same table. When the rule has
 * more affected URLs than were returned, the note says so. There is no CSV export for the issue.
 */
function AffectedUrls({ d, websiteId, auditId, params, update }: Pick<BodyProps, 'd' | 'websiteId' | 'auditId' | 'params' | 'update'>) {
  return (
    <div>
      <MdTable<SmAffected, SmListParams>
        name="Affected URLs" noun="URLs" scope={`${websiteId}|${auditId}|${d.issue.id}`} params={params} update={update}
        searchLabel="Search affected URLs" searchPlaceholder="Search by URL or keyword..." emptyTitle="No affected URLs" emptyText="No sitemap URLs are affected by this issue in this audit."
        listFilters={{ search: params.get('q')?.trim() || undefined }} filters={[]}
        rowKey={(r) => `${r.url}|${r.sitemapUrl}|${r.evidence}`}
        load={async (p) => pageAffected(d.affectedUrls, p)}
        columns={[
          { header: 'URL (from sitemap)', cell: (r) => <ExternalUrl url={r.url} /> },
          { header: 'Sitemap', cell: (r) => <Clip text={r.sitemapUrl} max={240} /> },
          { header: 'Issue Detail', cell: (r) => <Clip text={r.evidence} max={280} /> },
        ]}
      />
      {d.totalAffected > d.affectedUrls.length && (
        <p className="so-text-muted so-small mt-2 mb-0">Showing the first {formatNumber(d.affectedUrls.length)} of {formatNumber(d.totalAffected)} affected URLs.</p>
      )}
    </div>
  );
}

function Body({ d, websiteId, auditId, params, update, auditCode, canWrite, onStatusChanged }: BodyProps) {
  const i = d.issue;
  // GAP-24: the shared GAP-18 status actions (unified status for the rule across the website, or Ignore This Run for this audit); the detail reloads after.
  const statusApi = useIssueStatus(websiteId, auditId, onStatusChanged, updateSitemapIssueStatus);
  const tabParam = params.get('dtab');
  const tab: DetailTab = isDetailTab(tabParam) ? tabParam : 'affected';
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});
  const Icon = SEV_ICON[i.severity];

  const select = (t: DetailTab) => update({ dtab: t === 'affected' ? undefined : t, q: undefined, page: undefined, size: undefined });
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

  return (
    <div className="so-md__detail">
      <div className="so-md__detail-main">
        <Card>
          <div className="so-md__issue-head">
            <span className={`so-md__issue-icon so-md__issue-icon--${i.severity.toLowerCase()}`} aria-hidden="true"><Icon size={26} /></span>
            <div>
              <h3 className="so-md__issue-title">{i.ruleCode} — {i.ruleName}</h3>
              <p className="mb-1"><span className={severityClass(i.severity)}>{i.severity}</span></p>
            </div>
          </div>
          <p>{d.description}</p>
          <ul className="so-md__kpis" aria-label="Issue statistics">
            <li><span className="so-md__kpi-value">{formatNumber(d.totalAffected)}</span><span className="so-md__kpi-label">Affected URLs</span></li>
            <li><span className="so-md__kpi-value so-md__kpi-value--date">{i.firstDetectedAt ? formatDateTimeLong(i.firstDetectedAt) : '—'}</span><span className="so-md__kpi-label">First Detected</span></li>
            <li><span className="so-md__kpi-value so-md__kpi-value--date">{i.lastDetectedAt ? formatDateTimeLong(i.lastDetectedAt) : '—'}</span><span className="so-md__kpi-label">Last Detected</span></li>
          </ul>
        </Card>

        <div className="so-pf-tabs-card">
          <div className="so-pf-tabs" role="tablist" aria-label="Issue details" onKeyDown={onKeyDown}>
            {DETAIL_TABS.map((t) => (
              <button key={t.key} ref={(el) => { refs.current[t.key] = el; }} type="button" role="tab" id={`sm-itab-${t.key}`} aria-selected={t.key === tab}
                aria-controls="sm-itabpanel" tabIndex={t.key === tab ? 0 : -1} className="so-pf-tab" onClick={() => select(t.key)}>
                {t.label}{t.key === 'affected' ? ` (${formatNumber(d.totalAffected)})` : ''}
              </button>
            ))}
          </div>
          <div className="so-pf-tabpanel" role="tabpanel" id="sm-itabpanel" aria-labelledby={`sm-itab-${tab}`}>
            {tab === 'affected' && <AffectedUrls key={`${auditId}|${i.id}`} d={d} websiteId={websiteId} auditId={auditId} params={params} update={update} />}
            {tab === 'evidence' && <EvidencePanel d={d} />}
            {tab === 'rule' && <RuleDetailsTab d={d} />}
            {tab === 'history' && <IssueHistoryTab d={d} auditCode={auditCode(auditId)} />}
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
              ['Severity', <span key="s" className={severityClass(i.severity)}>{i.severity}</span>],
              ['Affected URLs', formatNumber(d.totalAffected)],
              ['Audit Run', <Link key="a" to={`${SITEMAPS_PATH}?websiteId=${encodeURIComponent(websiteId)}&auditId=${encodeURIComponent(auditId)}`}>{auditCode(auditId)}</Link>],
              ['Rule Version', i.ruleVersion],
            ]}
          />
        </Card>
        <Card>
          <h3 className="so-card__title"><Info size={18} /> Example</h3>
          <p className="mb-0 so-pf__dd">{dash(d.evidence ?? i.sampleEvidence)}</p>
        </Card>
        <Card>
          <h3 className="so-card__title"><Lightbulb size={18} /> Recommendation</h3>
          <p className="mb-0">{d.recommendation}</p>
        </Card>
        {statusApi.message && <Alert variant={statusApi.message.kind === 'success' ? 'success' : 'error'}>{statusApi.message.text}</Alert>}
        <QuickActions issue={i} canWrite={canWrite} busy={statusApi.busyId === i.id} onStatus={(s) => void statusApi.change(i.id, s)}
          fixTo={fixTaskPath(websiteId, auditId)} />
      </aside>
    </div>
  );
}

export function SitemapIssueDetailPage() {
  const { issueId } = useParams();
  const [params, setParams] = useSearchParams();
  const roles = useAppSelector((s) => s.auth.user?.roles);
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

  const detail = useRequest(valid ? `${websiteId}|${auditId}|${issueId}` : null, (signal) => getSitemapIssue(websiteId!, auditId!, issueId!, signal));
  const audits = useWebsiteData(valid ? websiteId : undefined, fetchAudits);
  const runs = audits.data?.items ?? [];
  const auditCode = (id: string) => {
    const run = runs.find((r) => r.jobId.toLowerCase() === id.toLowerCase());
    return run ? auditLabel(run, runs).split(' (')[0] : id;
  };
  const back = backToSitemapsPath(params, 'issues');
  const d = detail.data;
  const reload = detail.reload;
  const onStatusChanged = useCallback(() => reload(true), [reload]);

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li so-sm">
      <OnPageHeader
        websiteId={websiteId}
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Sitemap & Indexability Validation', to: back },
          { label: 'Issue Detail' },
        ]}
      />
      <p><Link to={back} className="so-md__back"><ArrowLeft size={16} /> Back to Sitemap Issues</Link></p>
      {!valid && <Alert variant="error">This issue link is incomplete. Return to Sitemaps and open the issue again.</Alert>}
      {detail.loading && !d && <div className="so-skeleton" role="status" aria-label="Loading issue details" />}
      {detail.error && <Alert variant="error">{detail.error} <Button type="button" onClick={() => detail.reload()}>Retry</Button></Alert>}
      {d && websiteId && auditId && (
        <Body d={d} websiteId={websiteId} auditId={auditId} params={params} update={update} auditCode={auditCode} canWrite={canChangeStatus(roles ?? [])}
          onStatusChanged={onStatusChanged} />
      )}
    </div>
  );
}
