import { useCallback, useRef, useState, type KeyboardEvent } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { ArrowLeft, Link2 } from '../../components/icons';
import { getCrawlHistory } from '../../api/crawlApi';
import { getSitemap, listSitemaps } from '../../api/sitemapApi';
import type { SmSitemap, SmSitemapDetail } from '../../types/sitemap';
import { isGuid } from '../problems/lib/problemSearch';
import { ONPAGE_PATH, SITEMAPS_PATH, formatDateTime, formatDateTimeLong, formatNumber, withWebsite } from './lib';
import { useWebsiteData } from './hooks';
import { OnPageHeader } from './components/OnPageHeader';
import { useRequest } from './pageFacts/hooks';
import { auditLabel } from './pageFacts/lib';
import { Facts, dash } from './contentQuality/IssueDetailPanels';
import { canChangeStatus, formatBytes } from './linksImages/lib';
import { DiscoveryTab, HistoryTab, SitemapQuickActions, SourceTab, ValidationTab } from './sitemap/SitemapDetailPanels';
import { InsightList } from './sitemap/SitemapSummary';
import { ExternalUrl, SitemapUrlsTable, StateChip } from './sitemap/SitemapTabs';
import { backToSitemapsPath, fixTaskPath, shareText, stateLabel } from './sitemap/lib';
import { useSitemapRun } from './sitemap/useSitemapActions';

// FE-ON-008: Sitemap Detail, opened from the Sitemaps tab. The audit comes from the URL, so every panel shows that audit's snapshot.

const fetchAudits = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);
const MAX_FILES = 100;

type DetailTab = 'urls' | 'validation' | 'source' | 'discovery' | 'history';
const DETAIL_TABS: ReadonlyArray<{ key: DetailTab; label: string }> = [
  { key: 'urls', label: 'Sitemap URLs' },
  { key: 'validation', label: 'Validation' },
  { key: 'source', label: 'Source XML' },
  { key: 'discovery', label: 'Discovery' },
  { key: 'history', label: 'History' },
];
const isDetailTab = (v: string | null): v is DetailTab => DETAIL_TABS.some((t) => t.key === v);
const TAB_KEYS = ['q', 'status', 'indexability', 'canonical', 'page', 'size'] as const;

type Update = (patch: Record<string, string | undefined>) => void;

/** The backend sends no insight sentences for a file, so each is a sentence over its own counts and message. */
function insightsOf(d: SmSitemapDetail) {
  const out: Array<{ tone: 'success' | 'warning' | 'info'; text: string }> = [];
  if (d.validationStatus === 'Valid') out.push({ tone: 'success', text: 'Sitemap is valid and within limits.' });
  if (d.validationStatus === 'Invalid' || d.validationStatus === 'Failed') out.push({ tone: 'warning', text: `Sitemap validation ${d.validationStatus === 'Failed' ? 'failed' : 'found it invalid'}${d.errorMessage ? `: ${d.errorMessage}` : '.'}` });
  if (d.errorCount > 0) out.push({ tone: 'warning', text: `${formatNumber(d.errorCount)} URLs have errors.` });
  if (d.warningCount > 0) out.push({ tone: 'info', text: `${formatNumber(d.warningCount)} URLs have warnings (for example canonical or indexability).` });
  return out;
}

interface BodyProps {
  d: SmSitemapDetail;
  all: SmSitemap[];
  websiteId: string;
  auditId: string;
  params: URLSearchParams;
  update: Update;
  canWrite: boolean;
  busy: boolean;
  onRevalidate: () => void;
}

function Body({ d, all, websiteId, auditId, params, update, canWrite, busy, onRevalidate }: BodyProps) {
  const tabParam = params.get('dtab');
  const tab: DetailTab = isDetailTab(tabParam) ? tabParam : 'urls';
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});

  const select = (t: DetailTab) => update({ dtab: t === 'urls' ? undefined : t, ...Object.fromEntries(TAB_KEYS.map((k) => [k, undefined])) });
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

  const validShare = shareText(d.validUrls, d.totalUrls);
  const kpis: Array<[string, string]> = [
    [formatNumber(d.totalUrls), 'Total URLs'],
    [`${formatNumber(d.validUrls)}${validShare ? ` (${validShare})` : ''}`, 'Valid URLs'],
    [formatNumber(d.warningCount), 'Warnings'],
    [formatNumber(d.errorCount), 'Errors'],
    [d.fileSizeBytes == null ? '—' : formatBytes(d.fileSizeBytes), 'File Size'],
    [d.lastModified ? formatDateTimeLong(d.lastModified) : '—', 'Last Modified'],
  ];
  const invalid = d.validationStatus === 'Invalid' || d.validationStatus === 'Failed';

  return (
    <div className="so-md__detail">
      <div className="so-md__detail-main">
        <Card>
          <div className="so-md__issue-head">
            <span className="so-md__issue-icon" aria-hidden="true"><Link2 size={26} /></span>
            <div>
              <h3 className="so-md__issue-title so-sm__url"><ExternalUrl url={d.sitemapUrl} /></h3>
              <p className="mb-1"><StateChip value={d.validationStatus} /></p>
            </div>
          </div>
          <p className="so-text-muted so-small">
            Type: {stateLabel(d.sitemapType)} <span aria-hidden="true">|</span> Discovered: {d.discoverySource ? stateLabel(d.discoverySource) : 'unavailable'} <span aria-hidden="true">|</span> Parent index: {d.parentSitemapUrl ? <ExternalUrl url={d.parentSitemapUrl} /> : 'none'}
          </p>
          {invalid && <Alert variant="error">This sitemap is {d.validationStatus.toLowerCase()}{d.errorMessage ? `: ${d.errorMessage}` : '. See the Validation tab for details.'}</Alert>}
          <ul className="so-md__kpis so-sm__kpis" aria-label="Sitemap statistics">
            {kpis.map(([value, label]) => <li key={label}><span className={`so-md__kpi-value${label === 'Last Modified' ? ' so-md__kpi-value--date' : ''}`}>{value}</span><span className="so-md__kpi-label">{label}</span></li>)}
          </ul>
        </Card>

        <div className="so-pf-tabs-card">
          <div className="so-pf-tabs" role="tablist" aria-label="Sitemap details" onKeyDown={onKeyDown}>
            {DETAIL_TABS.map((t) => (
              <button key={t.key} ref={(el) => { refs.current[t.key] = el; }} type="button" role="tab" id={`sm-dtab-${t.key}`} aria-selected={t.key === tab}
                aria-controls="sm-dtabpanel" tabIndex={t.key === tab ? 0 : -1} className="so-pf-tab" onClick={() => select(t.key)}>
                {t.label}{t.key === 'urls' ? ` (${formatNumber(d.totalUrls)})` : ''}
              </button>
            ))}
          </div>
          <div className="so-pf-tabpanel" role="tabpanel" id="sm-dtabpanel" aria-labelledby={`sm-dtab-${tab}`}>
            {tab === 'urls' && (
              // No CSV export: the backend has none, and the visible rows are never exported client-side.
              <SitemapUrlsTable key={d.id} websiteId={websiteId} auditId={auditId} params={params} update={update} sitemapId={d.id} scope={`${websiteId}|${auditId}`} mode="urls" />
            )}
            {tab === 'validation' && <ValidationTab d={d} />}
            {tab === 'source' && <SourceTab websiteId={websiteId} auditId={auditId} d={d} />}
            {tab === 'discovery' && <DiscoveryTab d={d} websiteId={websiteId} auditId={auditId} all={all} />}
            {tab === 'history' && <HistoryTab />}
          </div>
        </div>
      </div>

      <aside className="so-md__detail-side" aria-label="Sitemap summary">
        <Card>
          <h3 className="so-card__title">Sitemap Summary</h3>
          <Facts
            rows={[
              ['Sitemap URL', <ExternalUrl key="u" url={d.sitemapUrl} />],
              ['Type', stateLabel(d.sitemapType)],
              ['URLs', formatNumber(d.totalUrls)],
              ['Valid URLs', `${formatNumber(d.validUrls)}${validShare ? ` (${validShare})` : ''}`],
              ['Warnings', formatNumber(d.warningCount)],
              ['Errors', formatNumber(d.errorCount)],
              ['File size', d.fileSizeBytes == null ? dash(null) : formatBytes(d.fileSizeBytes)],
              ['Last modified', d.lastModified ? formatDateTime(d.lastModified) : dash(null)],
              ['Discovery source', d.discoverySource ? stateLabel(d.discoverySource) : dash(null)],
            ]}
          />
        </Card>
        <InsightList insights={insightsOf(d)} title="Related Insights" empty="No insights are available for this sitemap." />
        <SitemapQuickActions detail={d} canWrite={canWrite} busy={busy} onRevalidate={onRevalidate} fixTo={fixTaskPath(websiteId, auditId)} />
      </aside>
    </div>
  );
}

export function SitemapDetailPage() {
  const { sitemapId } = useParams();
  const [params, setParams] = useSearchParams();
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const websiteId = params.get('websiteId') ?? undefined;
  const auditId = params.get('auditId') ?? undefined;
  const valid = !!sitemapId && isGuid(sitemapId) && !!auditId && isGuid(auditId) && isGuid(websiteId);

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

  // `version` re-reads the detail after a revalidation was requested.
  const [version, setVersion] = useState(0);
  const onRunDone = useCallback(() => setVersion((v) => v + 1), []);
  const key = valid ? `${websiteId}|${auditId}|${sitemapId}|${version}` : null;
  const detail = useRequest(key, (signal) => getSitemap(websiteId!, auditId!, sitemapId!, signal));
  // The audit's files give the nested sitemaps of the Discovery tab.
  const files = useRequest(key, (signal) => listSitemaps(websiteId!, auditId!, { pageNumber: 1, pageSize: MAX_FILES }, signal));
  const audits = useWebsiteData(valid ? websiteId : undefined, fetchAudits);
  const runs = audits.data?.items ?? [];
  const run = runs.find((r) => r.jobId.toLowerCase() === auditId?.toLowerCase());
  const back = backToSitemapsPath(params);
  const d = detail.data;

  const runApi = useSitemapRun(websiteId, auditId, onRunDone);

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li so-sm">
      <OnPageHeader
        websiteId={websiteId}
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Sitemap & Indexability Validation', to: back },
          { label: 'Sitemap Detail' },
        ]}
      />
      <p><Link to={back} className="so-md__back"><ArrowLeft size={16} /> Back to Sitemaps</Link></p>
      {run && <p className="so-text-muted so-small">Audit run: {auditLabel(run, runs)}. <Link to={`${SITEMAPS_PATH}?websiteId=${encodeURIComponent(websiteId!)}&auditId=${encodeURIComponent(auditId!)}`}>Open the dashboard</Link></p>}
      {!valid && <Alert variant="error">This sitemap link is incomplete. Return to Sitemaps and open the sitemap again.</Alert>}
      {runApi.message && <Alert variant={runApi.message.kind}>{runApi.message.text}</Alert>}
      {detail.loading && !d && <div className="so-skeleton" role="status" aria-label="Loading sitemap details" />}
      {detail.error && <Alert variant="error">{detail.error} <Button type="button" onClick={() => detail.reload()}>Retry</Button></Alert>}
      {d && websiteId && auditId && (
        <Body d={d} all={files.data?.items ?? []} websiteId={websiteId} auditId={auditId} params={params} update={update} canWrite={canChangeStatus(roles ?? [])}
          busy={runApi.busy} onRevalidate={() => void runApi.run()} />
      )}
    </div>
  );
}
