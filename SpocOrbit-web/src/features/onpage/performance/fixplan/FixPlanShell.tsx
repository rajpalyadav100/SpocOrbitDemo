import { useCallback, type ReactNode } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../../../app/hooks';
import type { Crumb } from '../../../../components/Breadcrumbs';
import type { Website } from '../../../../types';
import { OnPageHeader } from '../../components/OnPageHeader';
import { WebsiteGate } from '../../components/WebsiteGate';
import { useSelectedWebsite } from '../../hooks';
import { canChangeStatus } from '../../linksImages/lib';

// FE-ON-012-F2: the frame every fix-plan screen shares: header, website gate, and the URL-held context (website, audit, filters, page).
// `update` merges a patch into the query string (undefined removes a key), so filters and paging survive reload and back/forward.

export interface FixPlanContext {
  website: Website;
  websiteId: string;
  auditId?: string;
  /** Role-based hint only; the server's permission flags on each response decide what is really allowed. */
  canWrite: boolean;
  params: URLSearchParams;
  update: (patch: Record<string, string | undefined>, replace?: boolean) => void;
}

interface Props {
  title: string;
  description: string;
  crumbs: (websiteId: string | undefined, auditId: string | undefined) => Crumb[];
  children: (ctx: FixPlanContext) => ReactNode;
}

export function FixPlanShell({ title, description, crumbs, children }: Props) {
  const { websites, status, error, website, reloadWebsites } = useSelectedWebsite();
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const [params, setParams] = useSearchParams();
  const auditId = params.get('auditId') ?? undefined;

  const update = useCallback(
    (patch: Record<string, string | undefined>, replace = false) =>
      setParams((prev) => {
        const next = new URLSearchParams(prev);
        for (const [k, v] of Object.entries(patch)) {
          if (v === undefined) next.delete(k);
          else next.set(k, v);
        }
        return next;
      }, { replace }),
    [setParams],
  );

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li so-sm so-sd so-km so-rec so-pp so-fp">
      <OnPageHeader websiteId={website?.id} title={title} description={description} crumbs={crumbs(website?.id, auditId)} />
      <WebsiteGate status={status} error={error} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && children({ website, websiteId: website.id, auditId, canWrite: canChangeStatus(roles ?? []), params, update })}
      </WebsiteGate>
    </div>
  );
}
