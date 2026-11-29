import { useEffect, useRef, useState } from 'react';
import { useParams, Link, useLocation, useNavigate } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { PageHeader } from '../../components/PageHeader';
import { Card } from '../../components/Card';
import { Alert } from '../../components/Alert';
import { toErrorMessage } from '../../api/client';
import { getProblemDetail } from '../../api/problemsApi';
import type { ProblemDetail, ProblemSource } from '../../types/problems';
import { A11yDisclaimer } from '../accessibility/components';
import { isGuid } from './lib/problemSearch';
import { changeLabel, formatDate, sourceLabel } from './lib/labels';
import { PROBLEM_COPY } from './copy';
import { httpStatus } from './hooks';
import { ChangeStatusChip, SeverityBadge } from './components/ProblemChips';
import {
  EvidenceRenderer, ProblemGuidance, ProblemHistory, ProblemNotices, ProblemTags, ProblemWhere,
} from './components/ProblemDetailSections';
import type { ProblemListState } from './ProblemDashboardPage';
import { problemFixPath } from '../fixes/lib/routes';
import { VerifyFixPanel } from '../verification/VerifyFixPanel';
import { WorkflowStatusChip } from '../verification/VerifiedFixedChip';

export function ProblemDetailPage() {
  const { source, id } = useParams<{ source: string; id: string }>();
  const location = useLocation();
  const navigate = useNavigate();
  const orgId = useAppSelector((s) => s.auth.user?.organizationId);
  const initialOrg = useRef(orgId);
  const listState = location.state as ProblemListState | null;
  const validRoute = (source === 'Seo' || source === 'Accessibility') && isGuid(id);
  const [notFound, setNotFound] = useState(false);
  const [problem, setProblem] = useState<ProblemDetail | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // The problem belongs to the previous workspace: go back to the dashboard with filters cleared.
  useEffect(() => {
    if (initialOrg.current !== orgId) navigate('/problems', { replace: true });
  }, [orgId, navigate]);

  useEffect(() => {
    if (!validRoute) return;
    setLoading(true);
    setError(null);
    setNotFound(false);
    getProblemDetail(source as ProblemSource, id!)
      .then(setProblem)
      .catch((e) => {
        if (httpStatus(e) === 404) setNotFound(true);
        else setError(toErrorMessage(e));
      })
      .finally(() => setLoading(false));
  }, [source, id, validRoute]);

  // DG-FIX-002: a finished verification changes status/problemStatus, so refetch the authoritative detail.
  const refreshProblem = () => {
    if (!source || !id) return;
    getProblemDetail(source as ProblemSource, id).then(setProblem).catch((e) => setError(toErrorMessage(e)));
  };

  // A malformed id is "not found" without calling the API.
  if (!validRoute || notFound) {
    return (
      <>
        <PageHeader eyebrow="Monitoring" title="Problem" />
        <Card>
          <div className="so-empty">
            <div className="so-empty__title">Not found</div>
            <div className="so-text-muted">{PROBLEM_COPY.notFound}</div>
            <Link to="/problems" className="so-finding__link">Back to problems</Link>
          </div>
        </Card>
      </>
    );
  }

  const backTo = listState?.from ?? '/problems';
  const backState = listState ? { restoreScroll: listState.restoreScroll } : undefined;
  const siblings = listState?.siblings ?? [];
  const at = siblings.findIndex((s) => s.id === id);
  const prev = at > 0 ? siblings[at - 1] : null;
  const next = at >= 0 && at < siblings.length - 1 ? siblings[at + 1] : null;
  const showFixCenter = problem?.guidance?.fixCenterAvailable !== false;

  return (
    <>
      <nav aria-label="Breadcrumb" className="so-a11y-crumbs so-small">
        <ol>
          <li><Link to={backTo} state={backState}>Problems</Link></li>
          <li aria-current="page">{problem?.rule?.title ?? problem?.ruleCode ?? 'Problem'}</li>
        </ol>
      </nav>
      <PageHeader
        eyebrow="Monitoring"
        title={problem?.rule?.title ?? problem?.ruleCode ?? 'Problem detail'}
        description={problem ? problem.ruleCode : 'Loading…'}
        actions={
          <>
            {prev && <Link to={`/problems/${prev.source}/${prev.id}`} state={listState} className="so-finding__link">← Previous problem</Link>}
            {next && <Link to={`/problems/${next.source}/${next.id}`} state={listState} className="so-finding__link">Next problem →</Link>}
            <Link to={backTo} state={backState} className="so-finding__link">← Back to problems</Link>
          </>
        }
      />

      {loading && <Card><p className="so-text-muted mb-0" aria-busy="true">Loading…</p></Card>}
      {error && <Alert variant="error">{error}</Alert>}

      {problem && (
        <>
          <Card>
            <div className="so-problem-detail__head">
              <SeverityBadge severity={problem.severity} />
              <ChangeStatusChip status={problem.changeStatus} />
              {problem.reviewType === 'NeedsReview' && <span className="so-badge so-status so-status--review">Needs review</span>}
              <span className="so-text-muted">{sourceLabel(problem.source)}</span>
              <span className="so-text-muted">Status: <WorkflowStatusChip status={problem.status} /></span>
            </div>
            <ProblemNotices problem={problem} />
          </Card>

          <Card>
            <h3 className="so-card__title">What changed</h3>
            <p className="mb-0">{problem.changeExplanation || (problem.changeStatus ? changeLabel(problem.changeStatus) : '—')}</p>
          </Card>

          <Card>
            <h3 className="so-card__title">Where</h3>
            <ProblemWhere problem={problem} />
          </Card>

          <Card>
            <h3 className="so-card__title">Why it matters</h3>
            <p className="so-finding__desc">{problem.rule?.description ?? problem.description}</p>
            <ProblemTags tags={problem.rule?.tags ?? []} />
            {problem.impact && <p className="so-text-muted so-small">Impact: {problem.impact}</p>}
          </Card>

          <Card>
            <h3 className="so-card__title">Evidence</h3>
            <EvidenceRenderer problem={problem} />
          </Card>

          <Card>
            <h3 className="so-card__title">History</h3>
            <ProblemHistory problem={problem} />
          </Card>

          <Card>
            <h3 className="so-card__title">How to fix</h3>
            <ProblemGuidance problem={problem} />
            {problem.source === 'Accessibility' && problem.disclaimer && <A11yDisclaimer text={problem.disclaimer} footer />}
            <p className="so-text-muted so-small mb-0">Last seen {formatDate(problem.lastSeenAt)}</p>
          </Card>

          <Card>
            <p className="so-text-muted so-small mb-0">
              To ignore this problem (won't-fix / false positive), open it on the{' '}
              <Link to={problem.source === 'Seo' ? '/seo' : '/accessibility'} className="so-finding__link">
                {problem.source === 'Seo' ? 'SEO issues' : 'Accessibility'} page
              </Link>. A problem is marked fixed only after a verification passes.
            </p>
          </Card>

          {/* FE-FIX-001: the guided fix page replaced the inline Fix Center card. */}
          {showFixCenter && (
            <Card>
              <h3 className="so-card__title">Fix this problem</h3>
              <Link to={problemFixPath(problem.source, problem.id)} className="btn so-btn so-btn-primary">How to fix</Link>
            </Card>
          )}

          <Card>
            <h3 className="so-card__title">Verify fix</h3>
            <VerifyFixPanel
              source={problem.source}
              findingId={problem.id}
              workflowStatus={problem.status}
              ruleTitle={problem.rule?.title ?? problem.ruleCode}
              pageUrl={problem.url}
              disclaimer={problem.source === 'Accessibility' ? problem.disclaimer : null}
              onFinished={refreshProblem}
              passedActions={<Link to={backTo} state={backState} className="so-finding__link">Back to problems</Link>}
            />
          </Card>
        </>
      )}
    </>
  );
}
