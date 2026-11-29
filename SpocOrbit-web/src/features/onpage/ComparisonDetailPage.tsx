import { Link, useParams } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Card } from '../../components/Card';
import { ArrowLeft } from '../../components/icons';
import { getAuditComparison, getAuditSnapshot } from '../../api/auditMonitoringApi';
import { isGuid } from '../problems/lib/problemSearch';
import { useSelectedWebsite } from './hooks';
import { useRequest } from './pageFacts/hooks';
import { ONPAGE_PATH, formatDateTimeLong, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { RecTabs } from './recommendations/RecTabs';
import { AuditMonitoringNav, CompatibilityWarning, Kpi, RequestState, Score } from './auditMonitoring/Bits';
import { IssueChangesTab, MetricsTab, PageChangesTab } from './auditMonitoring/ComparisonTabs';
import { useUrlState } from './auditMonitoring/hooks';
import { auditCode, historyPath, signed, snapshotPath } from './auditMonitoring/lib';

type CmpTab = 'metrics' | 'issues' | 'pages';
const TABS: ReadonlyArray<{ key: CmpTab; label: string }> = [{ key: 'metrics', label: 'Metric Comparison' }, { key: 'issues', label: 'Issue Changes' }, { key: 'pages', label: 'Page Changes' }];
const isTab = (v: string | null): v is CmpTab => TABS.some((t) => t.key === v);

/** FE-ON-013-F1.5: Comparison Detail and Change Analysis. */
export function ComparisonDetailPage() {
  const { comparisonId } = useParams();
  const { websites, status, error: websitesError, website, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const { params, update } = useUrlState();
  const valid = isGuid(comparisonId);
  const cmp = useRequest(websiteId && valid ? `${websiteId}|${comparisonId}` : null, (signal) => getAuditComparison(websiteId!, comparisonId!, undefined, signal));
  const c = cmp.data;
  const r = c?.comparison;
  // The comparison holds ids only; the audit dates come from the two snapshots. A failure here only leaves the dates out.
  const prev = useRequest(websiteId && r ? `${websiteId}|${r.fromSnapshotId}` : null, (signal) => getAuditSnapshot(websiteId!, r!.fromSnapshotId, signal));
  const curr = useRequest(websiteId && r ? `${websiteId}|${r.toSnapshotId}` : null, (signal) => getAuditSnapshot(websiteId!, r!.toSnapshotId, signal));
  const tabParam = params.get('tab');
  const tab: CmpTab = isTab(tabParam) ? tabParam : 'metrics';
  const overall = r?.scoreDifferences.find((m) => m.metric === 'overall');
  const comparable = !!r && !r.ruleSetVersionsDiffer;
  const dateOf = (d: typeof prev.data) => (d ? formatDateTimeLong(d.audit.completedAt ?? d.audit.startedAt) : '—');

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-am">
      <OnPageHeader
        websiteId={websiteId}
        title="Compare Audit Snapshots"
        description="Changes between two audit runs: what improved, regressed or stayed the same."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Audit History', to: historyPath(websiteId) }, { label: 'Comparison' }]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <AuditMonitoringNav websiteId={website.id} />
            <Link to={historyPath(website.id, 'comparisons')} className="so-am__back"><ArrowLeft size={14} /> Back to Audit History</Link>
            {!valid ? (
              <Alert variant="error">This comparison link is not valid. Open a comparison from Audit History.</Alert>
            ) : (
              <RequestState loading={cmp.loading && !c} error={cmp.error} onRetry={() => cmp.reload()}>
                {c && r && (
                  <>
                    <Card>
                      <dl className="so-am__facts">
                        <div><dt>Website</dt><dd>{website.name}</dd></div>
                        <div><dt>Previous audit</dt><dd><Link to={snapshotPath(r.fromSnapshotId, website.id)}>{auditCode(r.fromSnapshotId)}</Link> · {dateOf(prev.data)}</dd></div>
                        <div><dt>Current audit</dt><dd><Link to={snapshotPath(r.toSnapshotId, website.id)}>{auditCode(r.toSnapshotId)}</Link> · {dateOf(curr.data)}</dd></div>
                        <div><dt>Rule-set versions</dt><dd>{r.fromRuleSetVersion ?? 'Unavailable'} → {r.toRuleSetVersion ?? 'Unavailable'}</dd></div>
                        <div><dt>Compared</dt><dd>{formatDateTimeLong(c.createdAt)}</dd></div>
                        <div><dt>Status</dt><dd>{r.dataState}</dd></div>
                      </dl>
                    </Card>
                    <CompatibilityWarning differ={r.ruleSetVersionsDiffer} from={r.fromRuleSetVersion} to={r.toRuleSetVersion} warning={r.warning} dataState={r.dataState} />
                    <div className="so-am__metrics so-am__metrics--5" role="group" aria-label="Comparison summary">
                      <Kpi label="Previous Score" value={<Score value={overall?.from} />} />
                      <Kpi label="Current Score" value={<Score value={overall?.to} />} />
                      <Kpi label="Score Difference" value={comparable && overall?.delta != null ? signed(overall.delta) : <span className="so-am__na">{comparable ? 'Unavailable' : 'Not comparable'}</span>} />
                      <Kpi label="Issues Before" value={r.totals.fromTotal} />
                      <Kpi label="Issues After" value={r.totals.toTotal} />
                      <Kpi label="New Issues" value={r.totals.new} />
                      <Kpi label="Resolved Issues" value={r.totals.resolved} />
                      <Kpi label="Persistent Issues" value={r.totals.persistent} />
                      <Kpi label="Regressed Issues" value={r.totals.regressed} />
                    </div>
                    <RecTabs label="Comparison sections" idPrefix="am-cmp" tabs={TABS} active={tab} onSelect={(t) => update({ tab: t === 'metrics' ? undefined : t })}>
                      {tab === 'metrics' && <MetricsTab comparison={c} />}
                      {tab === 'issues' && <IssueChangesTab websiteId={website.id} comparison={c} params={params} update={update} />}
                      {tab === 'pages' && <PageChangesTab websiteId={website.id} comparison={c} params={params} update={update} />}
                    </RecTabs>
                  </>
                )}
              </RequestState>
            )}
          </div>
        )}
      </WebsiteGate>
    </div>
  );
}
