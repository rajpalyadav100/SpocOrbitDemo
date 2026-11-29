import { useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { CalendarClock, GitCompare, Play, RefreshCw } from '../../components/icons';
import { getAuditMonitoringOverview } from '../../api/auditMonitoringApi';
import { getCrawlStatus, startCrawl } from '../../api/crawlApi';
import { newIdempotencyKey } from '../verification/lib';
import { useSelectedWebsite, useWebsiteData } from './hooks';
import { useRequest } from './pageFacts/hooks';
import { ONPAGE_PATH, crawlErrorMessage, isActiveCrawl, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { AuditMonitoringNav, Kpi, RequestState } from './auditMonitoring/Bits';
import { IssueStatusDonut, LifecycleTrendChart, toCounts } from './auditMonitoring/Charts';
import { useUrlState } from './auditMonitoring/hooks';
import { PERIODS, comparePath, historyPath, lifecyclePath, periodOf, signed } from './auditMonitoring/lib';
import { schedulesPath } from './auditSchedule/lib';

/** "+3 vs previous period", or an honest "no comparison" when the backend sends no previous period. */
const note = (current: number, previous: number | undefined): string => (previous == null ? 'No comparison available' : `${signed(current - previous)} vs previous period`);

/** FE-ON-013-F1.1: Audit Monitoring Dashboard. Page-local data; every statistic comes from the overview endpoint. */
export function AuditMonitoringPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const { params, update } = useUrlState();
  const period = periodOf(params);

  const [version, setVersion] = useState(0);
  const overview = useRequest(websiteId ? `${websiteId}|${period}|${version}` : null, (signal) => getAuditMonitoringOverview(websiteId!, period, signal));
  const crawl = useWebsiteData(websiteId, getCrawlStatus);
  const active = isActiveCrawl(crawl.data?.latestJob?.status);

  const [starting, setStarting] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const keyRef = useRef<string | null>(null);

  const runAudit = async () => {
    if (!websiteId || starting) return;
    setStarting(true);
    setNotice(null);
    setActionError(null);
    keyRef.current ??= newIdempotencyKey();
    try {
      await startCrawl(websiteId, keyRef.current);
      keyRef.current = null;
      setNotice('Audit request accepted. History updates when the audit finishes.');
      crawl.reload(true);
    } catch (e) {
      setActionError(crawlErrorMessage(e));
    } finally {
      setStarting(false);
    }
  };

  const verified = website?.verificationStatus === 'Verified';
  const o = overview.data;

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-am">
      <OnPageHeader
        websiteId={websiteId}
        title="Audit Monitoring"
        description="Track audit runs, changes and overall SEO health over time."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Audit Monitoring' }]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <AuditMonitoringNav websiteId={website.id} />
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              <label className="so-pf__filter">
                <span>Period:</span>
                <select value={String(period)} onChange={(e) => update({ period: e.target.value })}>
                  {PERIODS.map((p) => <option key={p.value} value={p.value}>{p.label}</option>)}
                </select>
              </label>
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={() => setVersion((v) => v + 1)} disabled={overview.loading}><RefreshCw size={16} />Refresh</Button>
                <Link to={schedulesPath(website.id)} className="btn so-btn so-onpage__btn"><CalendarClock size={16} />Schedule</Link>
                <Button
                  variant="primary"
                  className="so-onpage__btn so-onpage__btn--primary"
                  disabled={!verified || active || starting}
                  onClick={() => void runAudit()}
                  title={!verified ? 'Verify this website before running an audit' : undefined}
                >
                  <Play size={12} />{active ? 'Audit in progress' : starting ? 'Starting…' : 'Run Audit'}
                </Button>
              </div>
            </div>
            {!verified && <Alert variant="info">This website is {website.verificationStatus.toLowerCase()}. Verify ownership before running an audit. <Link to="/websites">Verify this website</Link></Alert>}
            {notice && <Alert variant="success">{notice}</Alert>}
            {actionError && <Alert variant="error">{actionError}</Alert>}

            <RequestState loading={overview.loading && !o} error={overview.error} onRetry={() => overview.reload()}>
              {o && (
                <>
                  <div className="so-am__metrics" role="group" aria-label={`Audit summary, last ${period} days`}>
                    <Kpi label="Total Audits" value={o.current.totalAudits} note={note(o.current.totalAudits, o.previous?.totalAudits)} />
                    <Kpi label="Issues Resolved" value={o.current.resolvedIssues} note={note(o.current.resolvedIssues, o.previous?.resolvedIssues)} />
                    <Kpi label="New Issues" value={o.current.newIssues} note={note(o.current.newIssues, o.previous?.newIssues)} />
                    <Kpi label="Regressed Issues" value={o.current.regressedIssues} note={note(o.current.regressedIssues, o.previous?.regressedIssues)} />
                    <Kpi label="Persistent Issues" value={o.persistentIssues} note="Current total; no period comparison" />
                  </div>
                  {o.dataState !== 'Available' && <Alert variant="info">Some audit history is {o.dataState === 'Partial' ? 'incomplete' : 'unavailable'}, so these figures may be partial.</Alert>}
                  {o.current.totalAudits === 0 && (
                    <Card>
                      <div className="so-empty">
                        <div className="so-empty__title">No audit history yet</div>
                        <div className="so-text-muted">Run an audit to start building history and issue trends.</div>
                      </div>
                    </Card>
                  )}
                  <div className="so-pp__two">
                    <Card><h3 className="so-card__title">Audit Trend – Issues Over Time</h3><LifecycleTrendChart points={o.trend} /></Card>
                    <Card><h3 className="so-card__title">Current Issue Status</h3><IssueStatusDonut counts={toCounts(o.lifecycleDistribution)} /></Card>
                  </div>
                </>
              )}
            </RequestState>

            <div className="so-am__links">
              <Link to={historyPath(website.id)} className="btn so-btn">View Audit History</Link>
              <Link to={comparePath(website.id)} className="btn so-btn"><GitCompare size={16} />Compare Audits</Link>
              <Link to={lifecyclePath(website.id)} className="btn so-btn">View Issue Lifecycle</Link>
            </div>
          </div>
        )}
      </WebsiteGate>
    </div>
  );
}
