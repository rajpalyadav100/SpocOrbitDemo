import { useCallback, useRef, useState, type KeyboardEvent } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { ArrowLeft, CircleX, Info, Lightbulb, TriangleAlert } from '../../components/icons';
import { getCrawlHistory } from '../../api/crawlApi';
import { getStructuredDataIssue } from '../../api/structuredDataApi';
import type { SdIssueDetail } from '../../types/structuredData';
import { isGuid } from '../problems/lib/problemSearch';
import { ONPAGE_PATH, formatDateTimeLong, formatNumber, withWebsite } from './lib';
import { useWebsiteData } from './hooks';
import { OnPageHeader } from './components/OnPageHeader';
import { useRequest } from './pageFacts/hooks';
import { auditLabel } from './pageFacts/lib';
import { Facts, dash } from './contentQuality/IssueDetailPanels';
import { canChangeStatus } from './linksImages/lib';
import { AffectedPagesTab, EvidencePanel, IssueHistoryTab, IssueQuickActions, RuleDetailsTab } from './structuredData/IssueDetailPanels';
import { IssueStatusBadge, SeverityBadge } from './structuredData/StatusBadges';
import { backToStructuredDataPath, dashboardPath, fixTaskPath } from './structuredData/lib';
import { useStructuredDataIssueStatus } from './structuredData/useStructuredDataActions';

// FE-ON-009: Structured Data Issue Detail, opened from the Issues tab. The audit comes from the URL, so every panel shows that audit's snapshot.

const fetchAudits = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);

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

interface BodyProps {
  d: SdIssueDetail;
  websiteId: string;
  auditId: string;
  params: URLSearchParams;
  update: Update;
  auditCode: (id: string) => string;
  canWrite: boolean;
  statusApi: ReturnType<typeof useStructuredDataIssueStatus>;
}

function Body({ d, websiteId, auditId, params, update, auditCode, canWrite, statusApi }: BodyProps) {
  const i = d.issue;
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
              <p className="mb-1"><SeverityBadge value={i.severity} /> <IssueStatusBadge value={i.status} /></p>
              <p className="so-text-muted so-small mb-1">Schema type: {i.schemaType || 'Not available'} <span aria-hidden="true">|</span> Category: {i.category}</p>
            </div>
          </div>
          <p>{d.description}</p>
          <ul className="so-md__kpis" aria-label="Issue statistics">
            <li><span className="so-md__kpi-value">{formatNumber(i.affectedPages)}</span><span className="so-md__kpi-label">Affected Pages</span></li>
            <li><span className="so-md__kpi-value so-md__kpi-value--date">{i.firstDetectedAt ? formatDateTimeLong(i.firstDetectedAt) : '—'}</span><span className="so-md__kpi-label">First Detected</span></li>
            <li><span className="so-md__kpi-value so-md__kpi-value--date">{i.lastDetectedAt ? formatDateTimeLong(i.lastDetectedAt) : '—'}</span><span className="so-md__kpi-label">Last Detected</span></li>
          </ul>
        </Card>

        <div className="so-pf-tabs-card">
          <div className="so-pf-tabs" role="tablist" aria-label="Issue details" onKeyDown={onKeyDown}>
            {DETAIL_TABS.map((t) => (
              <button key={t.key} ref={(el) => { refs.current[t.key] = el; }} type="button" role="tab" id={`sd-itab-${t.key}`} aria-selected={t.key === tab}
                aria-controls="sd-itabpanel" tabIndex={t.key === tab ? 0 : -1} className="so-pf-tab" onClick={() => select(t.key)}>
                {t.label}{t.key === 'affected' ? ` (${formatNumber(i.affectedPages)})` : ''}
              </button>
            ))}
          </div>
          <div className="so-pf-tabpanel" role="tabpanel" id="sd-itabpanel" aria-labelledby={`sd-itab-${tab}`}>
            {tab === 'affected' && <AffectedPagesTab key={`${auditId}|${i.id}`} d={d} scope={`${websiteId}|${auditId}|${i.id}`} params={params} update={update} />}
            {tab === 'evidence' && <EvidencePanel d={d} />}
            {tab === 'rule' && <RuleDetailsTab d={d} />}
            {tab === 'history' && <IssueHistoryTab d={d} auditCode={auditCode} />}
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
              ['Schema Type', dash(i.schemaType)],
              ['Category', i.category],
              ['Severity', <SeverityBadge key="s" value={i.severity} />],
              ['Affected Pages', formatNumber(i.affectedPages)],
              ['Audit Run', <Link key="a" to={dashboardPath(websiteId, auditId)}>{auditCode(auditId)}</Link>],
              ['Rule Version', i.ruleVersion],
              ['Validator Version', dash(d.validatorVersion)],
              ['Validation Source', dash(d.validationSource)],
            ]}
          />
        </Card>
        <Card>
          <h3 className="so-card__title"><Info size={18} /> Example</h3>
          <p className="mb-0 so-pf__dd">{dash(i.exampleEvidence ?? d.affectedPages?.[0]?.message)}</p>
        </Card>
        <Card>
          <h3 className="so-card__title"><Lightbulb size={18} /> Recommendation</h3>
          <p className="mb-0">{d.recommendation}</p>
        </Card>
        <IssueQuickActions detail={d} canWrite={canWrite} statusApi={statusApi} fixTo={fixTaskPath(websiteId, auditId)} />
      </aside>
    </div>
  );
}

export function StructuredDataIssueDetailPage() {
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

  // `version` re-reads the detail after a status change, so the page shows the backend's state rather than a local patch.
  const [version, setVersion] = useState(0);
  const onStatusDone = useCallback(() => setVersion((v) => v + 1), []);
  const statusApi = useStructuredDataIssueStatus(websiteId, auditId, onStatusDone);
  const detail = useRequest(valid ? `${websiteId}|${auditId}|${issueId}|${version}` : null, (signal) => getStructuredDataIssue(websiteId!, auditId!, issueId!, signal), true);
  const audits = useWebsiteData(valid ? websiteId : undefined, fetchAudits);
  const runs = audits.data?.items ?? [];
  const auditCode = (id: string) => {
    const run = runs.find((r) => r.jobId.toLowerCase() === id.toLowerCase());
    return run ? auditLabel(run, runs).split(' (')[0] : id;
  };
  const back = backToStructuredDataPath(params, 'issues');
  const d = detail.data;

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li so-sm so-sd">
      <OnPageHeader
        websiteId={websiteId}
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Structured Data', to: back },
          { label: 'Issue Detail' },
        ]}
      />
      <p><Link to={back} className="so-md__back"><ArrowLeft size={16} /> Back to Structured Data Issues</Link></p>
      {!valid && <Alert variant="error">This issue link is incomplete. Return to Structured Data and open the issue again.</Alert>}
      {statusApi.message && <Alert variant={statusApi.message.kind}>{statusApi.message.text}</Alert>}
      {detail.loading && !d && <div className="so-skeleton" role="status" aria-label="Loading issue details" />}
      {detail.error && <Alert variant="error">{detail.error} <Button type="button" onClick={() => detail.reload()}>Retry</Button></Alert>}
      {d && websiteId && auditId && (
        <Body d={d} websiteId={websiteId} auditId={auditId} params={params} update={update} auditCode={auditCode} canWrite={canChangeStatus(roles ?? [])} statusApi={statusApi} />
      )}
    </div>
  );
}
