import { useCallback, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { ArrowLeft, TriangleAlert } from '../../components/icons';
import { getCrawlHistory } from '../../api/crawlApi';
import { getKeywordCandidate, getKeywordCandidateEvidence } from '../../api/keywordMappingApi';
import { isGuid } from '../problems/lib/problemSearch';
import { ONPAGE_PATH, withWebsite } from './lib';
import { useWebsiteData } from './hooks';
import { OnPageHeader } from './components/OnPageHeader';
import { useRequest } from './pageFacts/hooks';
import { auditLabel } from './pageFacts/lib';
import { Chip } from './metadata/MdTable';
import { canChangeStatus } from './linksImages/lib';
import {
  CandidateFacts, CandidateQuickActions, CandidateSummaryCards, ComparisonCard, CompetingPagesCard, RecommendationsCard, SignalsCard,
} from './keywordMapping/CandidateDetailPanels';
import { backToKeywordMappingPath, fixTaskPath, kmLabel } from './keywordMapping/lib';
import { useCandidateStatus } from './keywordMapping/useKeywordMappingActions';

// FE-ON-010.5: Cannibalization Candidate Detail, opened from the Cannibalization tab. Website and audit come from the URL, so every panel shows that audit's snapshot.
// A status change re-reads the candidate and its evidence from the backend instead of patching the screen locally.

const fetchAudits = (websiteId: string) => getCrawlHistory(websiteId, 1, 50);

export function KeywordMappingCandidateDetailPage() {
  const { candidateId } = useParams();
  const [params] = useSearchParams();
  const roles = useAppSelector((s) => s.auth.user?.roles);
  const websiteId = params.get('websiteId') ?? undefined;
  const auditId = params.get('auditId') ?? undefined;
  const valid = !!candidateId && isGuid(candidateId) && !!auditId && isGuid(auditId) && isGuid(websiteId);

  const [version, setVersion] = useState(0);
  const onStatusDone = useCallback(() => setVersion((v) => v + 1), []);
  const statusApi = useCandidateStatus(websiteId, auditId, onStatusDone);
  const key = valid ? `${websiteId}|${auditId}|${candidateId}|${version}` : null;
  const detail = useRequest(key, (signal) => getKeywordCandidate(websiteId!, auditId!, candidateId!, signal), true);
  const evidence = useRequest(key, (signal) => getKeywordCandidateEvidence(websiteId!, auditId!, candidateId!, signal), true);
  const audits = useWebsiteData(valid ? websiteId : undefined, fetchAudits);
  const runs = audits.data?.items ?? [];
  const run = runs.find((r) => r.jobId.toLowerCase() === auditId?.toLowerCase());
  const auditCode = run ? auditLabel(run, runs).split(' (')[0] : (auditId ?? '');

  const back = backToKeywordMappingPath(params);
  const d = detail.data;
  const c = d?.candidate;

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li so-sm so-sd so-km">
      <OnPageHeader
        websiteId={websiteId}
        title="Cannibalization Candidate"
        description="Pages that may compete for the same keyword. This is a potential issue, not a confirmed ranking penalty."
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Keyword Mapping', to: back },
          { label: 'Candidate Detail' },
        ]}
      />
      <p><Link to={back} className="so-md__back"><ArrowLeft size={16} /> Back to Cannibalization</Link></p>
      {!valid && <Alert variant="error">This candidate link is incomplete. Return to Keyword Mapping and open the candidate again.</Alert>}
      {statusApi.message && <Alert variant={statusApi.message.kind}>{statusApi.message.text}</Alert>}
      {detail.loading && !d && <div className="so-skeleton" role="status" aria-label="Loading candidate details" />}
      {detail.error && <Alert variant="error">{detail.error} <Button type="button" onClick={() => detail.reload()}>Retry</Button></Alert>}

      {d && c && websiteId && auditId && (
        <>
          <Card>
            <div className="so-md__issue-head">
              <span className="so-md__issue-icon so-md__issue-icon--warning" aria-hidden="true"><TriangleAlert size={26} /></span>
              <div>
                <h3 className="so-md__issue-title">{c.keyword} — Cannibalization Candidate</h3>
                <p className="mb-1"><Chip value={c.status} label={kmLabel(c.status)} /> <span className="so-text-muted so-small">Potential issue, not a confirmed ranking penalty</span></p>
              </div>
            </div>
            <p className="mb-0">{d.explanation || 'No explanation was returned for this candidate.'}</p>
          </Card>
          <CandidateSummaryCards c={c} />

          <div className="so-md__detail">
            <div className="so-md__detail-main">
              <CompetingPagesCard pages={d.competingPages ?? []} />
              <ComparisonCard evidence={evidence} />
            </div>
            <aside className="so-md__detail-side" aria-label="Candidate analysis and actions">
              <Card>
                <h3 className="so-card__title">Candidate</h3>
                <CandidateFacts c={c} auditCode={auditCode} />
              </Card>
              <SignalsCard evidence={evidence} />
              <RecommendationsCard items={d.recommendations ?? []} />
              <CandidateQuickActions c={c} canWrite={canChangeStatus(roles ?? [])} statusApi={statusApi} fixTo={fixTaskPath(websiteId, auditId)} />
            </aside>
          </div>
        </>
      )}
    </div>
  );
}
