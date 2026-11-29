import type { CmsConnection } from '../../../types/cms';
import { formatDateTime } from '../lib';
import { CmsStatusBadge, Facts } from './Bits';
import { formatOps } from './lib';

/** Read-only connection details. Credentials are never shown; only the backend's masked value, when it sends one. */
export function ConnectionDetail({ c, websiteName }: { c: CmsConnection; websiteName: string }) {
  return (
    <Facts
      items={[
        ['Provider', c.providerName],
        ['Website', websiteName],
        ['Connection Name', c.name],
        ['Connection Status', <CmsStatusBadge key="s" status={c.status} />],
        ['Supported Fields', formatOps(c.supportedFields)],
        ['Supported Publishing Operations', formatOps(c.supportedOperations)],
        ['Last Test Result', c.lastTestResult ?? '—'],
        ['Last Tested', formatDateTime(c.lastTestedAt)],
        ['Last Successful Connection', formatDateTime(c.lastSuccessAt)],
        ['Credential', c.maskedCredential ?? 'Hidden'],
        ['Created By', c.createdBy ?? '—'],
        ['Updated At', formatDateTime(c.updatedAt ?? c.createdAt)],
      ]}
    />
  );
}
