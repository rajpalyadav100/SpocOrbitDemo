import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Card } from '../../../components/Card';
import { getCmsConnection } from '../../../api/cmsApi';
import type { CmsConnection } from '../../../types/cms';
import { CmsPage, type CmsCtx } from './Bits';
import { ConnectionDetail } from './ConnectionDetail';
import { cmsConnectionsPath, cmsErrorMessage } from './lib';

// DG-ON-015 (FE-ON-015.3): connection details page (same panel the list opens in a drawer).

function Body({ websiteId, websiteName }: CmsCtx) {
  const { connectionId = '' } = useParams();
  const [data, setData] = useState<CmsConnection | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const ctrl = new AbortController();
    setData(null);
    setError(null);
    getCmsConnection(websiteId, connectionId, ctrl.signal).then(setData).catch((e) => { if (!ctrl.signal.aborted) setError(cmsErrorMessage(e)); });
    return () => ctrl.abort();
  }, [websiteId, connectionId]);

  return (
    <Card>
      {error && <Alert variant="error">{error}</Alert>}
      {!data && !error && <div className="so-skeleton" role="status" aria-label="Loading connection" />}
      {data && <ConnectionDetail c={data} websiteName={websiteName} />}
      <Link to={cmsConnectionsPath(websiteId)} className="btn so-btn">Back to CMS Connections</Link>
    </Card>
  );
}

export function CmsConnectionDetailPage() {
  return (
    <CmsPage title="CMS Connection Details" description="Provider, status and supported operations of this connection." crumb="Connection" noSelector>
      {(ctx) => <Body {...ctx} />}
    </CmsPage>
  );
}
