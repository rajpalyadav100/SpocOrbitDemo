import { useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { toErrorMessage } from '../../api/client';
import { compareAuditSnapshots, listAuditHistory } from '../../api/auditMonitoringApi';
import { useSelectedWebsite } from './hooks';
import { useRequest } from './pageFacts/hooks';
import { ONPAGE_PATH, formatDateTime, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { AuditMonitoringNav, Kpi, RequestState, Score } from './auditMonitoring/Bits';
import { useUrlState } from './auditMonitoring/hooks';
import { auditOptionLabel, comparisonPath, historyPath, ruleSetNotice, signed, validateCompare } from './auditMonitoring/lib';

/**
 * FE-ON-013-F1.4: choose two completed audits of one website and compare them. The selectors list only that website's completed audits,
 * so "same website" and "eligible" hold by construction; `validateCompare` still checks them. Selections live in the URL
 * (`previousId`, `currentId`), so Compare from a snapshot row keeps that snapshot as one side.
 */
export function CompareAuditsPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const { params, update } = useUrlState();
  const navigate = useNavigate();

  const audits = useRequest(
    websiteId ? `${websiteId}|compare-audits` : null,
    (signal) => listAuditHistory(websiteId!, { pageNumber: 1, pageSize: 100, status: 'Completed', sortBy: 'completed', sortDirection: 'desc' }, signal),
  );
  const items = audits.data?.items ?? [];
  const previous = items.find((a) => a.snapshotId === params.get('previousId'));
  const current = items.find((a) => a.snapshotId === params.get('currentId'));

  const [touched, setTouched] = useState(false);
  const [busy, setBusy] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);

  const errors = validateCompare(previous, current);
  const invalid = Object.keys(errors).length > 0;
  const notice = ruleSetNotice(previous, current);

  const choose = (field: 'previousId' | 'currentId', id: string) => {
    setTouched(true);
    setSubmitError(null);
    update({ [field]: id || undefined }, true);
  };

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (invalid || !websiteId || !previous || !current || busy) return;
    setBusy(true);
    setSubmitError(null);
    try {
      const result = await compareAuditSnapshots(websiteId, { fromSnapshotId: previous.snapshotId, toSnapshotId: current.snapshotId });
      navigate(comparisonPath(result.id, websiteId));
    } catch (err) {
      setSubmitError(toErrorMessage(err));
    } finally {
      setBusy(false);
    }
  };

  const label = (a: (typeof items)[number]) => auditOptionLabel(a, formatDateTime);
  const select = (field: 'previousId' | 'currentId', title: string, value: string | undefined, error?: string) => (
    <div className="so-am__field">
      <label htmlFor={`am-${field}`}>{title} <span aria-hidden="true">*</span></label>
      <select id={`am-${field}`} name={field} value={value ?? ''} aria-required="true" aria-invalid={touched && !!error} aria-describedby={touched && error ? `am-${field}-err` : undefined} onChange={(e) => choose(field, e.target.value)}>
        <option value="">Select an audit…</option>
        {items.map((a) => <option key={a.snapshotId} value={a.snapshotId}>{label(a)}</option>)}
      </select>
      {touched && error && <span id={`am-${field}-err`} className="so-am__err" role="alert">{error}</span>}
    </div>
  );

  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-am">
      <OnPageHeader
        websiteId={websiteId}
        title="Compare Audits"
        description="Analyze changes between two audit runs and see what improved or regressed."
        crumbs={[{ label: 'Monitoring' }, { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) }, { label: 'Audit History', to: historyPath(websiteId) }, { label: 'Compare' }]}
      />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <AuditMonitoringNav websiteId={website.id} />
            <Card>
              <form onSubmit={(e) => void onSubmit(e)} noValidate className="so-am__form" aria-label="Compare audits">
                <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
                <RequestState loading={audits.loading && !audits.data} error={audits.error} onRetry={() => audits.reload()}>
                  {items.length < 2 ? (
                    <div className="so-empty">
                      <div className="so-empty__title">Not enough completed audits</div>
                      <div className="so-text-muted">At least two completed audits are needed to compare. <Link to={historyPath(website.id)}>Open Audit History</Link></div>
                    </div>
                  ) : (
                    <>
                      <div className="so-am__selects">
                        {select('previousId', 'Previous Audit', previous?.snapshotId, errors.previous)}
                        {select('currentId', 'Current Audit', current?.snapshotId, errors.current)}
                      </div>
                      {errors.form && <Alert variant="error">{errors.form}</Alert>}
                      {notice && <div className="so-am__warn" role="status">{notice}</div>}
                      {submitError && <Alert variant="error">{submitError}</Alert>}
                    </>
                  )}
                </RequestState>
                <div className="so-am__links">
                  <Link to={historyPath(website.id)} className="btn so-btn">Cancel</Link>
                  <Button type="submit" variant="primary" disabled={invalid || busy}>{busy ? 'Comparing…' : 'Compare Audits'}</Button>
                </div>
              </form>
            </Card>

            {previous && current && !errors.form && (
              <div className="so-am__metrics" role="group" aria-label="Selected audits">
                <Kpi label="Previous Audit Score" value={<Score value={previous.overallScore} />} />
                <Kpi label="Current Audit Score" value={<Score value={current.overallScore} />} note={previous.overallScore != null && current.overallScore != null ? `${signed(current.overallScore - previous.overallScore)} pts` : undefined} />
                <Kpi label="Total Issues" value={current.totalIssues} note={`${signed(current.totalIssues - previous.totalIssues)} vs previous`} />
                <Kpi label="New Issues" value={current.newIssues} />
                <Kpi label="Resolved Issues" value={current.resolvedIssues} />
                <Kpi label="Regressed Issues" value={current.regressedIssues} />
              </div>
            )}
          </div>
        )}
      </WebsiteGate>
    </div>
  );
}
