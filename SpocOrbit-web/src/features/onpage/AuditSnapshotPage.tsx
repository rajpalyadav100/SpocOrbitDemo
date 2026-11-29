import { Link, useParams } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Card } from '../../components/Card';
import { ArrowLeft, GitCompare } from '../../components/icons';
import { exportAuditSnapshot, getAuditSnapshot } from '../../api/auditMonitoringApi';
import { isGuid } from '../problems/lib/problemSearch';
import { useSelectedWebsite } from './hooks';
import { useRequest } from './pageFacts/hooks';
import { ONPAGE_PATH, formatDateTimeLong, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { RecTabs } from './recommendations/RecTabs';
import { AuditMonitoringNav, AuditStatusBadge, CsvDownloadButton, RequestState } from './auditMonitoring/Bits';
import { useUrlState } from './auditMonitoring/hooks';
import { LogTab, IssuesTab, PagesTab, RecommendationsTab, SummaryTab } from './auditMonitoring/SnapshotTabs';
import { auditCode, comparePath, durationText, historyPath, isCompleted, typeLabel } from './auditMonitoring/lib';

type SnapTab = 'summary' | 'issues' | 'recommendations' | 'pages' | 'log';
const TABS: ReadonlyArray<{ key: SnapTab; label: string }> = [
  { key: 'summary', label: 'Summary' }, { key: 'issues', label: 'Issues' }, { key: 'recommendations', label: 'Recommendations' },
  { key: 'pages', label: 'Pages' }, { key: 'log', label: 'Log & Details' },
];
const isTab = (v: string | null): v is SnapTab => TABS.some((t) => t.key === v);

/** FE-ON-013-F1.3: Audit Snapshot Detail. Website comes from `?websiteId=`, tab and filters from the URL. */
export function AuditSnapshotPage() {
  const { snapshotId } = useParams();
  const { websites, status, error: websitesError, website, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const { params, update } = useUrlState();
  const valid = isGuid(snapshotId);
  const snap = useRequest(websiteId && valid ? `${websiteId}|${snapshotId}` : null, (signal) => getAuditSnapshot(websiteId!, snapshotId!, signal));
  const d = snap.data;
  const s = d?.audit;
  const tabParam = params.get('tab');
  const tab: SnapTab = isTab(tabParam) ? tabParam : 'summary';
  const code = s ? (s.name || auditCode(s.snapshotId)) : valid ? auditCode(snapshotId!) : '';

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-am">
      <OnPageHeader
        websiteId={websiteId}
        title={code ? `Audit Snapshot – ${code}` : 'Audit Snapshot'}
        description="Audit snapshot with full metrics, issue summary and recommendations."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Audit History', to: historyPath(websiteId) }, { label: code || 'Snapshot' }]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <AuditMonitoringNav websiteId={website.id} />
            <Link to={historyPath(website.id)} className="so-am__back"><ArrowLeft size={14} /> Back to Audit History</Link>
            {!valid ? (
              <Alert variant="error">This snapshot link is not valid. Open a snapshot from Audit History.</Alert>
            ) : (
              <RequestState loading={snap.loading && !s} error={snap.error} onRetry={() => snap.reload()}>
                {d && s && (
                  <>
                    <Card>
                      <div className="so-am__head">
                        <dl className="so-am__facts">
                          <div><dt>Audit ID</dt><dd title={s.snapshotId}>{code}</dd></div>
                          <div><dt>Website</dt><dd>{website.name}</dd></div>
                          <div><dt>Type</dt><dd>{typeLabel(s.auditType)}</dd></div>
                          <div><dt>Status</dt><dd><AuditStatusBadge status={s.auditStatus} /></dd></div>
                          <div><dt>Started</dt><dd>{formatDateTimeLong(s.startedAt)}</dd></div>
                          <div><dt>Completed</dt><dd>{formatDateTimeLong(s.completedAt)}</dd></div>
                          <div><dt>Duration</dt><dd>{durationText(d.execution?.durationSeconds)}</dd></div>
                        </dl>
                        <div className="so-am__head-actions">
                          {/* Design gap 6: the snapshot's stored issues as CSV. */}
                          <CsvDownloadButton label="Download" run={() => exportAuditSnapshot(website.id, s.snapshotId)} />
                          {isCompleted(s.auditStatus) && <Link to={comparePath(website.id, s.snapshotId)} className="btn so-btn"><GitCompare size={16} />Compare</Link>}
                        </div>
                      </div>
                      {!isCompleted(s.auditStatus) && <Alert variant={s.auditStatus === 'Failed' ? 'error' : 'info'}>This audit is {s.auditStatus.toLowerCase()}, so it is not a completed snapshot. Its figures may be incomplete.</Alert>}
                    </Card>
                    <RecTabs label="Snapshot sections" idPrefix="am-snap" tabs={TABS} active={tab} onSelect={(t) => update({ tab: t === 'summary' ? undefined : t })}>
                      {tab === 'summary' && <SummaryTab detail={d} />}
                      {tab === 'issues' && <IssuesTab websiteId={website.id} detail={d} params={params} update={update} />}
                      {tab === 'recommendations' && <RecommendationsTab websiteId={website.id} detail={d} params={params} update={update} />}
                      {tab === 'pages' && <PagesTab websiteId={website.id} detail={d} params={params} update={update} />}
                      {tab === 'log' && <LogTab detail={d} />}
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
