import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { CircleCheck, CircleX, Info, TriangleAlert } from '../../../components/icons';
import { useAppSelector } from '../../../app/hooks';
import { listCmsProviders } from '../../../api/cmsApi';
import type { CmsAccess, CmsProvider } from '../../../types/cms';
import { useSelectedWebsite, useWebsiteData } from '../hooks';
import { ONPAGE_PATH, RECOMMENDATIONS_PATH, withWebsite } from '../lib';
import { isAdminRole } from '../auditSchedule/lib';
import { OnPageHeader } from '../components/OnPageHeader';
import { WebsiteGate } from '../components/WebsiteGate';
import { WebsiteSelector } from '../components/WebsiteSelector';
import { CHECK_LABEL, cmsPath, humanize, statusTone, type Tone } from './lib';

// DG-ON-015: shared page frame, feature gate and status badge for the CMS pages.

const ICON: Record<Tone, typeof Info> = { ok: CircleCheck, bad: CircleX, warn: TriangleAlert, info: Info, neutral: Info };

/** Status is always icon + text, never colour alone. */
export function CmsStatusBadge({ status }: { status: string }) {
  const tone = statusTone(status);
  const Icon = ICON[tone];
  const label = (CHECK_LABEL as Record<string, string>)[status] ?? humanize(status);
  return <span className={`so-cms__badge so-cms__badge--${tone}`}><Icon size={14} aria-hidden="true" />{label}</span>;
}

export function Facts({ items }: { items: Array<[string, ReactNode]> }) {
  return (
    <dl className="so-cms__facts">
      {items.map(([k, v]) => (
        <div key={k} className="so-cms__fact"><dt>{k}</dt><dd>{v}</dd></div>
      ))}
    </dl>
  );
}

export interface CmsCtx {
  websiteId: string;
  websiteName: string;
  access: CmsAccess;
  providers: CmsProvider[];
}

interface FrameProps {
  title: string;
  description: string;
  /** Last breadcrumb. Omit on the overview page. */
  crumb?: string;
  /** Hide the website selector on pages that belong to one change. */
  noSelector?: boolean;
  actions?: ReactNode;
  children: (ctx: CmsCtx) => ReactNode;
}

/**
 * Header + website gate + CMS feature gate. The provider call doubles as the capability check: when the backend reports the feature
 * disabled, nothing else is rendered or requested, and the existing recommendations stay reachable.
 */
export function CmsPage({ title, description, crumb, noSelector, actions, children }: FrameProps) {
  const { websites, status, error, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const websiteId = website?.id;
  const crumbs = [
    { label: 'Monitoring' },
    { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
    ...(crumb ? [{ label: 'CMS Integration', to: cmsPath(websiteId) }, { label: crumb }] : [{ label: 'CMS Integration' }]),
  ];
  return (
    <div className="so-onpage so-crawl so-pf so-md so-pp so-am so-cms">
      <OnPageHeader websiteId={websiteId} title={title} description={description} crumbs={crumbs} />
      <WebsiteGate status={status} error={error} websiteCount={websites.length} onRetry={reloadWebsites} emptyTitle="No websites available">
        {website && (
          <div className="so-am__stack">
            <div className="so-onpage__toolbar">
              {noSelector ? <span>Website: <strong>{website.name}</strong></span> : <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />}
              {actions && <div className="so-onpage__actions">{actions}</div>}
            </div>
            <CmsGate websiteId={website.id}>{(ctx) => children({ ...ctx, websiteId: website.id, websiteName: website.name })}</CmsGate>
          </div>
        )}
      </WebsiteGate>
    </div>
  );
}

function CmsGate({ websiteId, children }: { websiteId: string; children: (ctx: { access: CmsAccess; providers: CmsProvider[] }) => ReactNode }) {
  const { data, loading, error, reload } = useWebsiteData(websiteId, listCmsProviders);
  const roles = useAppSelector((s) => s.auth.user?.roles);
  if (loading && !data) return <div className="so-skeleton" role="status" aria-label="Loading CMS integration" />;
  if (error && !data) {
    return (
      <Card>
        <Alert variant="error">{error}</Alert>
        <Button type="button" onClick={() => reload()}>Try again</Button>
      </Card>
    );
  }
  if (!data) return null;
  if (!data.access.enabled) {
    return (
      <Card>
        <div className="so-empty">
          <div className="so-empty__title">CMS integration is not available</div>
          <div className="so-text-muted mb-2">CMS publishing is not enabled for this organization or website. Your SEO recommendations are unaffected.</div>
          <Link to={withWebsite(RECOMMENDATIONS_PATH, websiteId)} className="btn so-btn so-btn-primary">Go to Recommendations</Link>
        </div>
      </Card>
    );
  }
  // The backend lets only owners and admins connect, approve, publish and roll back (OrgAdmin). Other roles get the read-only view instead of buttons that answer 403.
  const restricted = roles !== undefined && !isAdminRole(roles);
  const access = restricted ? { ...data.access, canConnect: false, canManage: false, canApprove: false, canPublish: false, canRollback: false } : data.access;
  return <>{children({ access, providers: data.providers })}</>;
}

/** Visible explanation for a missing permission (never a tooltip only). */
export function NoPermission({ what }: { what: string }) {
  return <Alert variant="info">You do not have permission to {what}. Ask an organization admin for access.</Alert>;
}
