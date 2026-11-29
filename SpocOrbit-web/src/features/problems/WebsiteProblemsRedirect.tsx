import { Navigate, useParams } from 'react-router-dom';
import { isGuid, problemsPath } from './lib/problemSearch';

/** /websites/:websiteId/problems → /problems?websiteId=… (DG-PROB-001 FE). */
export function WebsiteProblemsRedirect() {
  const { websiteId } = useParams();
  return <Navigate to={isGuid(websiteId) ? problemsPath({ websiteId: [websiteId] }) : '/problems'} replace />;
}
