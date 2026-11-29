import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { StatCard } from '../../../components/StatCard';
import { listCmsChanges, listCmsConnections } from '../../../api/cmsApi';
import { RECOMMENDATIONS_PATH, formatDateTime, pagePath, withWebsite } from '../lib';
import { useWebsiteData } from '../hooks';
import { CmsPage, CmsStatusBadge, Facts, type CmsCtx } from './Bits';
import { changeLink, cmsAuditPath, cmsConnectPath, cmsConnectionsPath, cmsRecommendationsPath, formatOps, humanize } from './lib';

// DG-ON-015 (FE-ON-015.1): CMS Integration Overview. Counts are the backend's; when it sends none the cards show "—".

const loadChanges = (websiteId: string) => listCmsChanges({ websiteId, pageNumber: 1, pageSize: 5 });
const loadConnections = (websiteId: string) => listCmsConnections({ websiteId, pageNumber: 1, pageSize: 5 });

function Body({ websiteId, websiteName, access }: CmsCtx) {
  const changes = useWebsiteData(websiteId, loadChanges);
  const conns = useWebsiteData(websiteId, loadConnections);
  const s = changes.data?.summary ?? null;
  const num = (n: number | undefined) => (n === undefined ? '—' : n);
  const conn = conns.data?.items[0];

  return (
    <>
      <div className="so-cms__row">
        <span>Selected website: <strong>{websiteName}</strong></span>
        <span>CMS connection: {conn ? <CmsStatusBadge status={conn.status} /> : <span className="so-text-muted">None</span>}</span>
        {access.canConnect && <Link to={cmsConnectPath(websiteId)} className="btn so-btn so-btn-primary">Connect CMS</Link>}
      </div>

      <div className="so-am__metrics so-am__metrics--5">
        <StatCard label="Connected CMS" value={num(s?.connected)} />
        <StatCard label="Pending Changes" value={num(s?.pending)} />
        <StatCard label="Applied Changes" value={num(s?.applied)} />
        <StatCard label="Failed Changes" value={num(s?.failed)} />
        <StatCard label="Available Rollbacks" value={num(s?.rollbacks)} />
      </div>

      <Card>
        <h2 className="so-card__title">Connection Summary</h2>
        {conns.loading && !conns.data && <div className="so-skeleton" role="status" aria-label="Loading connections" />}
        {conns.error && <Alert variant="error">{conns.error} <Button type="button" onClick={() => conns.reload()}>Retry</Button></Alert>}
        {conns.data && !conn && (
          <div className="so-empty">
            <div className="so-empty__title">No CMS connections</div>
            <div className="so-text-muted">{access.canConnect ? 'Connect a CMS to apply approved SEO changes to this website.' : 'No CMS is connected to this website.'}</div>
          </div>
        )}
        {conn && (
          <Facts
            items={[
              ['CMS Provider', conn.providerName],
              ['Connection Name', conn.name],
              ['Website', websiteName],
              ['Connection Status', <CmsStatusBadge key="s" status={conn.status} />],
              ['Last Tested', formatDateTime(conn.lastTestedAt)],
              ['Last Successful Connection', formatDateTime(conn.lastSuccessAt)],
              ['Supported Operations', formatOps(conn.supportedOperations)],
            ]}
          />
        )}
      </Card>

      <Card>
        <h2 className="so-card__title">Recent Change Applications</h2>
        {changes.loading && !changes.data && <div className="so-skeleton" role="status" aria-label="Loading changes" />}
        {changes.error && <Alert variant="error">{changes.error} <Button type="button" onClick={() => changes.reload()}>Retry</Button></Alert>}
        {changes.data && changes.data.items.length === 0 && (
          <div className="so-empty">
            <div className="so-empty__title">No publishing history</div>
            <div className="so-text-muted">Approved changes you apply to your CMS will appear here.</div>
          </div>
        )}
        {changes.data && changes.data.items.length > 0 && (
          <div className="so-table-scroll">
            <table className="so-table" aria-label="Recent change applications">
              <thead>
                <tr>
                  <th scope="col">Page URL</th><th scope="col">Recommendation</th><th scope="col">CMS Provider</th><th scope="col">Change Type</th>
                  <th scope="col">Status</th><th scope="col">Requested By</th><th scope="col">Updated At</th><th scope="col">Actions</th>
                </tr>
              </thead>
              <tbody>
                {changes.data.items.map((c) => (
                  <tr key={c.id}>
                    <td title={c.pageUrl}>{pagePath(c.pageUrl)}</td>
                    <td>{c.recommendationTitle}</td>
                    <td>{c.providerName}</td>
                    <td>{humanize(c.changeType)}</td>
                    <td><CmsStatusBadge status={c.status} /></td>
                    <td>{c.requestedBy}</td>
                    <td>{formatDateTime(c.updatedAt)}</td>
                    <td><Link to={changeLink({ ...c, websiteId })} aria-label={`Open change on ${pagePath(c.pageUrl)}`}>Open</Link></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>

      <Card>
        <h2 className="so-card__title">Quick Actions</h2>
        <div className="so-pf__actions">
          {access.canConnect && <Link to={cmsConnectPath(websiteId)} className="btn so-btn">Connect CMS</Link>}
          <Link to={cmsConnectionsPath(websiteId)} className="btn so-btn">Manage Connections</Link>
          <Link to={cmsRecommendationsPath(websiteId)} className="btn so-btn">View Recommendations</Link>
          {/* There is no separate history page: the table above and the audit log are the publishing history. */}
          <Link to={cmsAuditPath(websiteId)} className="btn so-btn">View Publishing History</Link>
          {access.canViewAudit && <Link to={cmsAuditPath(websiteId)} className="btn so-btn">View Audit Logs</Link>}
          <Link to={withWebsite(RECOMMENDATIONS_PATH, websiteId)} className="btn so-btn">SEO Recommendations</Link>
        </div>
      </Card>
    </>
  );
}

export function CmsOverviewPage() {
  return (
    <CmsPage title="CMS Integration" description="Review, approve and publish SEO recommendations directly to your CMS.">
      {(ctx) => <Body {...ctx} />}
    </CmsPage>
  );
}
