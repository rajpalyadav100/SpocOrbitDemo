import { useCallback, useRef, type KeyboardEvent } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { ArrowLeft, Braces } from '../../components/icons';
import { getCrawlHistory } from '../../api/crawlApi';
import { getStructuredDataEntity } from '../../api/structuredDataApi';
import type { SdEntityDetail } from '../../types/structuredData';
import { isGuid } from '../problems/lib/problemSearch';
import { ONPAGE_PATH, formatDateTimeLong, formatNumber, withWebsite } from './lib';
import { useWebsiteData } from './hooks';
import { OnPageHeader } from './components/OnPageHeader';
import { useRequest } from './pageFacts/hooks';
import { auditLabel } from './pageFacts/lib';
import { Facts, dash } from './contentQuality/IssueDetailPanels';
import { ExternalUrl } from './sitemap/SitemapTabs';
import { CopyButton, PreviewPanel, PropertyValidationTable } from './structuredData/EntityDetailPanels';
import { EligibilityBadge, FormatText, ParsingBadge, ValidationBadge } from './structuredData/StatusBadges';
import { backToStructuredDataPath, dashboardPath } from './structuredData/lib';

// FE-ON-009: Schema Entity Detail, opened from the Schema Entities tab. The audit comes from the URL, so every panel shows that audit's snapshot.
// Parsing status, validation status and rich-result eligibility are separate; the property results are the backend's, never computed here.

const fetchAudits = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);

type DetailTab = 'preview' | 'properties';
const DETAIL_TABS: ReadonlyArray<{ key: DetailTab; label: string }> = [
  { key: 'preview', label: 'Structured Data Preview' },
  { key: 'properties', label: 'Property Validation' },
];
const isDetailTab = (v: string | null): v is DetailTab => DETAIL_TABS.some((t) => t.key === v);

type Update = (patch: Record<string, string | undefined>) => void;

interface BodyProps {
  d: SdEntityDetail;
  websiteId: string;
  params: URLSearchParams;
  update: Update;
  auditCode: (id: string) => string;
}

function Body({ d, websiteId, params, update, auditCode }: BodyProps) {
  const e = d.entity;
  const tabParam = params.get('dtab');
  const tab: DetailTab = isDetailTab(tabParam) ? tabParam : 'preview';
  const refs = useRef<Record<string, HTMLButtonElement | null>>({});

  const select = (t: DetailTab) => update({ dtab: t === 'preview' ? undefined : t });
  const onKeyDown = (ev: KeyboardEvent) => {
    const n = DETAIL_TABS.findIndex((t) => t.key === tab);
    let next = -1;
    if (ev.key === 'ArrowRight') next = (n + 1) % DETAIL_TABS.length;
    else if (ev.key === 'ArrowLeft') next = (n - 1 + DETAIL_TABS.length) % DETAIL_TABS.length;
    else if (ev.key === 'Home') next = 0;
    else if (ev.key === 'End') next = DETAIL_TABS.length - 1;
    if (next < 0) return;
    ev.preventDefault();
    select(DETAIL_TABS[next].key);
    refs.current[DETAIL_TABS[next].key]?.focus();
  };

  return (
    <div className="so-md__detail">
      <div className="so-md__detail-main">
        <Card>
          <div className="so-md__issue-head">
            <span className="so-md__issue-icon" aria-hidden="true"><Braces size={26} /></span>
            <div>
              <h3 className="so-md__issue-title">{e.entityName || `Unnamed ${e.schemaType ?? 'entity'}`}</h3>
              <p className="so-text-muted so-small mb-1">Schema type: {e.schemaType || 'Not available'} <span aria-hidden="true">|</span> Source format: <FormatText values={e.sourceFormat} /></p>
            </div>
          </div>
          <p className="so-sm__url"><ExternalUrl url={e.pageUrl} /> <CopyButton text={e.pageUrl} what="URL" label="Copy URL" /></p>
          <ul className="so-md__kpis so-sd__statuses" aria-label="Entity statuses">
            <li><span className="so-md__kpi-value"><ParsingBadge value={e.parsingStatus} /></span><span className="so-md__kpi-label">Parsing Status</span></li>
            <li><span className="so-md__kpi-value"><ValidationBadge value={e.validationStatus} /></span><span className="so-md__kpi-label">Validation Status</span></li>
            <li><span className="so-md__kpi-value"><EligibilityBadge value={e.richResultEligibility} /></span><span className="so-md__kpi-label">Rich-result Eligibility</span></li>
          </ul>
          <p className="so-text-muted so-small mb-0">{d.disclaimer || 'Eligibility is separate from validity and is not a guarantee that Google will show a rich result.'}</p>
        </Card>

        <div className="so-pf-tabs-card">
          <div className="so-pf-tabs" role="tablist" aria-label="Entity details" onKeyDown={onKeyDown}>
            {DETAIL_TABS.map((t) => (
              <button key={t.key} ref={(el) => { refs.current[t.key] = el; }} type="button" role="tab" id={`sd-etab-${t.key}`} aria-selected={t.key === tab}
                aria-controls="sd-etabpanel" tabIndex={t.key === tab ? 0 : -1} className="so-pf-tab" onClick={() => select(t.key)}>
                {t.label}{t.key === 'properties' ? ` (${formatNumber((d.properties ?? []).length)})` : ''}
              </button>
            ))}
          </div>
          <div className="so-pf-tabpanel" role="tabpanel" id="sd-etabpanel" aria-labelledby={`sd-etab-${tab}`}>
            {tab === 'preview' && <PreviewPanel d={d} />}
            {tab === 'properties' && <PropertyValidationTable properties={d.properties ?? []} />}
          </div>
        </div>
      </div>

      <aside className="so-md__detail-side" aria-label="Entity summary">
        <Card>
          <h3 className="so-card__title">Entity Summary</h3>
          <Facts
            rows={[
              ['Entity ID', e.id],
              ['Website', websiteId],
              ['Audit Run', <Link key="a" to={dashboardPath(websiteId, d.auditId)}>{auditCode(d.auditId)}</Link>],
              ['Entity Identifier', dash(d.entityIdentifier)],
              ['Detected', e.detectedAt ? formatDateTimeLong(e.detectedAt) : dash(null)],
              ['Validator Version', dash(e.validatorVersion)],
              ['Validation Source', dash(d.validationSource)],
            ]}
          />
        </Card>
      </aside>
    </div>
  );
}

export function StructuredDataEntityDetailPage() {
  const { entityId } = useParams();
  const [params, setParams] = useSearchParams();
  const websiteId = params.get('websiteId') ?? undefined;
  const auditId = params.get('auditId') ?? undefined;
  const valid = !!entityId && isGuid(entityId) && !!auditId && isGuid(auditId) && isGuid(websiteId);

  const update = useCallback(
    (patch: Record<string, string | undefined>) =>
      setParams((prev) => {
        const next = new URLSearchParams(prev);
        for (const [k, v] of Object.entries(patch)) {
          if (v === undefined) next.delete(k);
          else next.set(k, v);
        }
        return next;
      }),
    [setParams],
  );

  const detail = useRequest(valid ? `${websiteId}|${auditId}|${entityId}` : null, (signal) => getStructuredDataEntity(websiteId!, auditId!, entityId!, signal));
  const audits = useWebsiteData(valid ? websiteId : undefined, fetchAudits);
  const runs = audits.data?.items ?? [];
  const auditCode = (id: string) => {
    const run = runs.find((r) => r.jobId.toLowerCase() === id.toLowerCase());
    return run ? auditLabel(run, runs).split(' (')[0] : id;
  };
  const back = backToStructuredDataPath(params, 'entities');
  const d = detail.data;

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li so-sm so-sd">
      <OnPageHeader
        websiteId={websiteId}
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Structured Data', to: back },
          { label: 'Schema Entity Detail' },
        ]}
      />
      <p><Link to={back} className="so-md__back"><ArrowLeft size={16} /> Back to Schema Entities</Link></p>
      {!valid && <Alert variant="error">This entity link is incomplete. Return to Structured Data and open the entity again.</Alert>}
      {detail.loading && !d && <div className="so-skeleton" role="status" aria-label="Loading entity details" />}
      {detail.error && <Alert variant="error">{detail.error} <Button type="button" onClick={() => detail.reload()}>Retry</Button></Alert>}
      {d && websiteId && <Body d={d} websiteId={websiteId} params={params} update={update} auditCode={auditCode} />}
    </div>
  );
}
