import { useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { ArrowLeft, Pencil } from '../../components/icons';
import {
  completeRecommendation, getRecommendation, getRecommendationEvidence, listRecommendationIssues, reviewRecommendation,
} from '../../api/recommendationsApi';
import { isGuid } from '../problems/lib/problemSearch';
import { ONPAGE_PATH, withWebsite } from './lib';
import { OnPageHeader } from './components/OnPageHeader';
import { Chip } from './metadata/MdTable';
import { useRequest } from './pageFacts/hooks';
import { ApproveDialog, DismissDialog } from './recommendations/ActionDialogs';
import { AiSuggestionPanel, DetailsPanel } from './recommendations/DetailPanels';
import { EvidenceView, IssuesView } from './recommendations/EvidenceViews';
import { RecTabs } from './recommendations/RecTabs';
import { VersionsView } from './recommendations/VersionsView';
import { backToRecommendationsPath, can, recEditPath, recFixTaskPath, recLabel } from './recommendations/lib';
import { useRecAction } from './recommendations/useRecAction';

// FE-ON-011.3: Recommendation Detail with Details, AI Suggestions, Evidence, Related Issues and Versions. Website and audit come from the URL.
// Every action reloads the record from the backend; the buttons shown are the ones the server lists in `allowedActions`.

type DetailTab = 'details' | 'ai' | 'evidence' | 'issues' | 'versions';
const DETAIL_TABS: ReadonlyArray<{ key: DetailTab; label: string }> = [
  { key: 'details', label: 'Details' },
  { key: 'ai', label: 'AI Suggestions' },
  { key: 'evidence', label: 'Evidence' },
  { key: 'issues', label: 'Related Issues' },
  { key: 'versions', label: 'Versions' },
];
const isDetailTab = (v: string | null): v is DetailTab => DETAIL_TABS.some((t) => t.key === v);

export function RecommendationDetailPage() {
  const { recommendationId } = useParams();
  const [params, setParams] = useSearchParams();
  const websiteId = params.get('websiteId') ?? undefined;
  const auditId = params.get('auditId') ?? undefined;
  const valid = !!recommendationId && isGuid(recommendationId) && isGuid(websiteId);
  const tabParam = params.get('tab');
  const tab: DetailTab = isDetailTab(tabParam) ? tabParam : 'details';

  const [version, setVersion] = useState(0);
  const [seen, setSeen] = useState<ReadonlySet<DetailTab>>(() => new Set([tab]));
  const [approving, setApproving] = useState(false);
  const [dismissing, setDismissing] = useState(false);
  const reload = () => setVersion((v) => v + 1);
  const action = useRecAction(reload);

  const detail = useRequest(valid ? `detail|${websiteId}|${recommendationId}|${version}` : null, (signal) => getRecommendation(websiteId!, recommendationId!, signal), true);
  // A tab's data is requested when the tab is first opened and kept while the user switches between tabs.
  const evidence = useRequest(valid && seen.has('evidence') ? `evidence|${websiteId}|${recommendationId}` : null, (signal) => getRecommendationEvidence(websiteId!, recommendationId!, signal));
  const issues = useRequest(valid && seen.has('issues') ? `issues|${websiteId}|${recommendationId}` : null, (signal) => listRecommendationIssues(websiteId!, recommendationId!, signal));

  const selectTab = (t: DetailTab) => {
    setSeen((s) => new Set(s).add(t));
    setParams((prev) => {
      const next = new URLSearchParams(prev);
      next.set('tab', t);
      return next;
    }, { replace: true });
  };

  const back = backToRecommendationsPath(params);
  const d = detail.data;

  return (
    <div className="so-onpage so-crawl so-pf so-tech so-md so-cq so-li so-sm so-sd so-km so-rec">
      <OnPageHeader
        websiteId={websiteId}
        title="Recommendation Detail"
        description="Review the recommendation, evidence and AI suggestions, and manage its approval."
        crumbs={[
          { label: 'Monitoring' },
          { label: 'On-Page SEO', to: withWebsite(ONPAGE_PATH, websiteId) },
          { label: 'Recommendations', to: back },
          { label: 'Recommendation Detail' },
        ]}
      />
      <p><Link to={back} className="so-md__back"><ArrowLeft size={16} /> Back to Recommendations</Link></p>
      {!valid && <Alert variant="error">This recommendation link is incomplete. Return to Recommendations and open it again.</Alert>}
      {action.error && <Alert variant="error">{action.error}</Alert>}
      {detail.loading && !d && <div className="so-skeleton" role="status" aria-label="Loading recommendation" />}
      {detail.error && <Alert variant="error">{detail.error} <Button type="button" onClick={() => detail.reload()}>Retry</Button></Alert>}

      {d && websiteId && (
        <>
          <Card>
            <div className="so-onpage__card-head">
              <div>
                <h3 className="so-md__issue-title">{d.title}</h3>
                <p className="mb-0"><Chip value={d.priority} /> <Chip value={d.status} label={recLabel(d.status)} /> <span className="so-text-muted so-small">Approving does not change your live website.</span></p>
              </div>
              <div className="so-rec__btnrow">
                {can(d, 'approve') && <Button type="button" variant="primary" onClick={() => setApproving(true)}>Approve</Button>}
                {can(d, 'dismiss') && <Button type="button" onClick={() => setDismissing(true)}>Dismiss</Button>}
                {can(d, 'review') && d.status === 'Pending' && (
                  <Button type="button" disabled={action.busy} onClick={() => void action.run(() => reviewRecommendation(websiteId, d.id, 'InReview'), 'Moved to In Review.')}>Mark In Review</Button>
                )}
                {can(d, 'complete') && (
                  <Button type="button" disabled={action.busy} onClick={() => void action.run(() => completeRecommendation(websiteId, d.id), 'Recommendation completed.')}>Mark Completed</Button>
                )}
                {can(d, 'edit') && <Link to={recEditPath(d.id, websiteId, auditId)} className="btn so-btn"><Pencil size={16} /> Edit</Link>}
                {can(d, 'copy') && d.aiSuggestion && <Button type="button" disabled={action.busy} onClick={() => void action.copySuggestion(websiteId, d.id)}>Copy Suggestion</Button>}
                {can(d, 'createFixTask') && <Link to={recFixTaskPath(websiteId, auditId)} className="btn so-btn">Create Fix Task</Link>}
              </div>
            </div>
          </Card>

          <RecTabs label="Recommendation detail" idPrefix="rec-detail" tabs={DETAIL_TABS} active={tab} onSelect={selectTab}>
            {tab === 'details' && <DetailsPanel d={d} />}
            {tab === 'ai' && <AiSuggestionPanel key={d.updatedAt} websiteId={websiteId} d={d} onSaved={reload} />}
            {tab === 'evidence' && <EvidenceView req={evidence} />}
            {tab === 'issues' && <IssuesView req={issues} />}
            {tab === 'versions' && <VersionsView websiteId={websiteId} recommendationId={d.id} allowRestore={can(d, 'restore')} version={version} onRestored={reload} />}
          </RecTabs>

          {approving && <ApproveDialog websiteId={websiteId} item={d} onClose={() => setApproving(false)} onDone={reload} />}
          {dismissing && <DismissDialog websiteId={websiteId} item={d} onClose={() => setDismissing(false)} onDone={reload} />}
        </>
      )}
    </div>
  );
}
