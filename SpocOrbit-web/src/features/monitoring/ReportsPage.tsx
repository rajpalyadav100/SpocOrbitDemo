import { useEffect, useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { fetchWebsites } from '../websites/websitesSlice';
import { isGuid } from '../problems/lib/problemSearch';
import { PageHeader } from '../../components/PageHeader';
import { Card } from '../../components/Card';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Breadcrumbs } from '../../components/Breadcrumbs';
import { CalendarClock, Check, ChevronDown, CircleX, FileText, Globe, House, Mail, Timer } from '../../components/icons';
import { toErrorMessage } from '../../api/client';
import { getWeeklyReports, getWeeklyReportDetail } from '../../api/reportsApi';
import type { WeeklyReport, WeeklyReportDetail } from '../../types/reports';
import { DASHBOARD_PATH } from '../../routes/paths';

function statusBadgeClass(status: string): string {
  return `so-badge so-status so-status--${status.toLowerCase()}`;
}

export function ReportsPage() {
  const dispatch = useAppDispatch();
  const websites = useAppSelector((s) => s.websites.items);

  const [websiteId, setWebsiteId] = useState('');
  const [reports, setReports] = useState<WeeklyReport[] | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [detail, setDetail] = useState<WeeklyReportDetail | null>(null);
  const [detailLoading, setDetailLoading] = useState(false);
  const [detailError, setDetailError] = useState<string | null>(null);

  useEffect(() => {
    void dispatch(fetchWebsites());
  }, [dispatch]);

  // GAP-09: preselect ?websiteId when it is one of the user's websites; otherwise the first website.
  const [sp] = useSearchParams();
  const fromUrl = sp.get('websiteId');
  useEffect(() => {
    if (websiteId || websites.length === 0) return;
    const match = isGuid(fromUrl) ? websites.find((w) => w.id.toLowerCase() === fromUrl.toLowerCase()) : undefined;
    setWebsiteId((match ?? websites[0]).id);
  }, [websites, websiteId, fromUrl]);

  useEffect(() => {
    if (!websiteId) return;
    setLoading(true);
    setError(null);
    setSelectedId(null);
    setDetail(null);
    getWeeklyReports(websiteId)
      .then((r) => {
        setReports(r);
        if (r.length > 0) setSelectedId(r[0].id);
      })
      .catch((e) => setError(toErrorMessage(e)))
      .finally(() => setLoading(false));
  }, [websiteId]);

  useEffect(() => {
    if (!selectedId) return;
    setDetailLoading(true);
    setDetailError(null);
    getWeeklyReportDetail(selectedId)
      .then(setDetail)
      .catch((e) => setDetailError(toErrorMessage(e)))
      .finally(() => setDetailLoading(false));
  }, [selectedId]);

  const websiteOptions = useMemo(() => websites.map((w) => ({ id: w.id, label: w.name })), [websites]);

  // FE-UI-014: presentation only — used for the selector's name and verification pill.
  const selectedWebsite = websites.find((w) => w.id === websiteId);

  return (
    <div className="so-rpt">
      <div className="so-prob-crumbs">
        <House size={16} />
        <Breadcrumbs items={[{ label: 'Dashboard', to: DASHBOARD_PATH }, { label: 'Monitoring' }, { label: 'Reports' }]} />
      </div>
      <PageHeader
        icon={<FileText size={26} />}
        title="Reports"
        description="Weekly summaries of what changed, and who was notified."
      />

      <Card>
        <label className="so-field-inline so-rpt__website">
          <span>Website</span>
          <span className="so-rpt__wsel">
            <Globe size={18} className="so-rpt__wsel-icon" aria-hidden="true" />
            <span className="so-rpt__wsel-name">{selectedWebsite?.name ?? 'No websites'}</span>
            {selectedWebsite?.verificationStatus && (
              <span className={`so-rpt__vpill so-rpt__vpill--${selectedWebsite.verificationStatus.toLowerCase()}`}>
                {selectedWebsite.verificationStatus}
                {selectedWebsite.verificationStatus === 'Verified' ? <Check size={14} aria-hidden="true" />
                  : selectedWebsite.verificationStatus === 'Failed' ? <CircleX size={14} aria-hidden="true" />
                  : <Timer size={14} aria-hidden="true" />}
              </span>
            )}
            <ChevronDown size={18} className="so-rpt__wsel-end" aria-hidden="true" />
            <select value={websiteId} onChange={(e) => setWebsiteId(e.target.value)}>
              {websiteOptions.length === 0 && <option value="">No websites</option>}
              {websiteOptions.map((w) => <option key={w.id} value={w.id}>{w.label}</option>)}
            </select>
          </span>
        </label>
      </Card>

      {loading && <Card><p className="so-text-muted mb-0">Loading reports…</p></Card>}
      {error && <Alert variant="error">{error}</Alert>}

      {!loading && !error && reports && reports.length === 0 && (
        <Card>
          <div className="so-empty">
            <div className="so-empty__title">No reports yet</div>
            <div className="so-text-muted">A report is generated automatically after each website's first crawl, then roughly weekly.</div>
          </div>
        </Card>
      )}

      {reports && reports.length > 0 && (
        <Card>
          <h3 className="so-card__title so-rpt__title"><span className="so-rpt__title-icon" aria-hidden="true"><FileText size={18} /></span>Report history</h3>
          <div className="so-table-scroll">
            <table className="so-table" aria-label="Weekly reports">
              <thead>
                <tr>
                  <th scope="col">Generated</th>
                  <th scope="col">Summary</th>
                  <th scope="col" className="so-rpt__num">New</th>
                  <th scope="col" className="so-rpt__num">Regressed</th>
                  <th scope="col" className="so-rpt__num">Resolved</th>
                  <th scope="col"></th>
                </tr>
              </thead>
              <tbody>
                {reports.map((r) => (
                  <tr key={r.id}>
                    <td><span className="so-rpt__date"><CalendarClock size={16} aria-hidden="true" />{new Date(r.generatedAt).toLocaleString()}</span></td>
                    <td className="so-text-muted so-rpt__summary">{r.summary}</td>
                    <td className="so-rpt__num">{r.newCount}</td>
                    <td className="so-rpt__num">{r.regressedCount}</td>
                    <td className="so-rpt__num">{r.resolvedCount}</td>
                    <td className="so-rpt__action">
                      <Button variant={selectedId === r.id ? 'primary' : 'default'} onClick={() => setSelectedId(r.id)}>
                        View
                      </Button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Card>
      )}

      {selectedId && (
        <Card>
          <h3 className="so-card__title so-rpt__title"><span className="so-rpt__title-icon" aria-hidden="true"><Mail size={18} /></span>Report detail &amp; delivery status</h3>
          {detailLoading && <p className="so-text-muted mb-0">Loading…</p>}
          {detailError && <Alert variant="error">{detailError}</Alert>}

          {!detailLoading && detail && (
            <>
              <div className="so-rpt__info">
                <p className="so-finding__desc">{detail.report.summary}</p>
                <p className="so-text-muted so-small mb-0">
                  Period: {new Date(detail.report.periodStart).toLocaleDateString()} – {new Date(detail.report.periodEnd).toLocaleDateString()}
                </p>
              </div>

              <h4 className="so-card__title so-small so-rpt__subtitle">Email delivery status</h4>
              {detail.deliveries.length === 0 ? (
                <p className="so-text-muted so-small mb-0">No recipients were notified for this report (no one has notifications enabled, or none had this specific report queued).</p>
              ) : (
                <div className="so-table-scroll">
                  <table className="so-table" aria-label="Delivery status">
                    <thead>
                      <tr>
                        <th scope="col">Recipient</th>
                        <th scope="col">Status</th>
                        <th scope="col">Sent at</th>
                      </tr>
                    </thead>
                    <tbody>
                      {detail.deliveries.map((d) => (
                        <tr key={d.userId}>
                          <td>{d.email}</td>
                          <td>
                            <span className={statusBadgeClass(d.status)}>{d.status}</span>
                            {d.error && <span className="so-text-muted so-small so-rpt__error"> — {d.error}</span>}
                          </td>
                          <td className="so-text-muted">{d.sentAt ? new Date(d.sentAt).toLocaleString() : '—'}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </>
          )}
        </Card>
      )}
    </div>
  );
}
