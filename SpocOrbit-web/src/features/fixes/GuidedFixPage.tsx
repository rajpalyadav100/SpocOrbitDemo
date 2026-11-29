import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Card } from '../../components/Card';
import { toErrorMessage } from '../../api/client';
import type { FixRecommendation } from '../../types/fixes';
import type { ProblemSource } from '../../types/problems';
import { A11yDisclaimer, CopyButton, PageUrl } from '../accessibility/components';
import { formatDate } from '../problems/lib/labels';
import { isGuid } from '../problems/lib/problemSearch';
import { useMediaQuery } from '../problems/hooks';
import { ChangeStatusChip, SeverityBadge } from '../problems/components/ProblemChips';
import { EvidenceRenderer } from '../problems/components/ProblemDetailSections';
import { FIX_COPY } from './copy';
import { hasErrorCode, httpStatus, invalidateFixCache, traceIdOf, useAfterDelay, useProblemEvidence, useProblemFix } from './hooks';
import { isSafeExternalPageUrl } from './lib/links';
import { fixCenterPath, fixGroupPath } from './lib/routes';
import { presentationView } from './lib/presentation';
import { FixExamples } from './components/FixCodeBlock';
import { BeforeAfterFacts, ConfidencePanel, FixReferences, FixSteps, OtherElementsList } from './components/FixPanels';
import { FixActivityList } from './components/FixActivityList';
import { ClearReviewDialog, ReviewMarkChip, ReviewMarkDialog, ReviewMarkPanel } from './components/ReviewMark';
import { VerifyFixPanel } from '../verification/VerifyFixPanel';

// FE-FIX-001: Problem → Impact → Evidence → Fix on one page (all sections visible; not a wizard).

const SECTIONS = [
  { id: 'fix-problem', label: 'Problem' },
  { id: 'fix-impact', label: 'Impact' },
  { id: 'fix-evidence', label: 'Evidence' },
  { id: 'fix-fix', label: 'Fix' },
] as const;

function FixSectionNav({ active, onPick }: { active: string; onPick: (id: string) => void }) {
  return (
    <nav aria-label="Fix sections" className="so-fix-sectionnav">
      <ol>
        {SECTIONS.map((s, i) => (
          <li key={s.id}>
            <a href={`#${s.id}`} aria-current={active === s.id ? 'step' : undefined} onClick={() => onPick(s.id)}>
              <span className="so-fix-step" aria-hidden="true">{i + 1}</span> {s.label}
            </a>
          </li>
        ))}
      </ol>
    </nav>
  );
}

function SectionHeading({ n, id, children }: { n: number; id: string; children: string }) {
  return (
    <h2 id={id} className="so-card__title">
      <span className="so-fix-step" aria-hidden="true">{n}</span> {children}
    </h2>
  );
}

function pageLabel(url: string | null | undefined, website: string | undefined): string {
  let path = '';
  try { path = url ? new URL(url).pathname : ''; } catch { path = ''; }
  return [path || 'Whole site', website ? `(${website})` : ''].filter(Boolean).join(' ');
}

export function GuidedFixPage() {
  const { source, id } = useParams<{ source: string; id: string }>();
  const location = useLocation();
  const navigate = useNavigate();
  const orgId = useAppSelector((s) => s.auth.user?.organizationId);
  const initialOrg = useRef(orgId);
  const validRoute = (source === 'Seo' || source === 'Accessibility') && isGuid(id);
  const src = source as ProblemSource;
  const wide = useMediaQuery('(min-width: 1024px)');

  const fixQ = useProblemFix(src, id ?? '', validRoute);
  const evidenceQ = useProblemEvidence(src, id ?? '', validRoute);
  const preparing = useAfterDelay(fixQ.loading && !fixQ.data, 1000);

  const [active, setActive] = useState<string>(SECTIONS[0].id);
  const [evidenceOpen, setEvidenceOpen] = useState<boolean | null>(null);
  const [dialog, setDialog] = useState<'mark' | 'clear' | null>(null);
  const [announcement, setAnnouncement] = useState('');

  // A different workspace owns different problems: go to the Fix Center with filters cleared.
  useEffect(() => {
    if (initialOrg.current !== orgId) navigate(fixCenterPath(), { replace: true });
  }, [orgId, navigate]);

  const notFoundCard = (message: string, withLink = false) => (
    <Card>
      <div className="so-empty">
        <div className="so-empty__title">Not found</div>
        <div className="so-text-muted">{message}</div>
        {withLink && <Link to={`/problems/${source}/${id}`} className="so-finding__link">Back to problem details</Link>}
        {!withLink && <Link to={fixCenterPath()} className="so-finding__link">Back to Fix Center</Link>}
      </div>
    </Card>
  );

  // A malformed id is "not found" without calling the API.
  if (!validRoute) return notFoundCard(FIX_COPY.notFound);

  const error = fixQ.error;
  if (error != null && !fixQ.data) {
    if (httpStatus(error) === 404) return notFoundCard(FIX_COPY.notFound);
    if (hasErrorCode(error, 'FIX.NO_TEMPLATE')) return notFoundCard(FIX_COPY.noTemplate, true);
    const trace = traceIdOf(error);
    return (
      <Card>
        <Alert variant="error">
          {toErrorMessage(error)}
          {trace && <div className="so-small">Trace ID: <code>{trace}</code> <CopyButton text={trace} label="Copy" done="Trace ID copied" /></div>}
        </Alert>
        <Button type="button" onClick={invalidateFixCache}>Try again</Button>
      </Card>
    );
  }

  if (!fixQ.data) {
    return (
      <Card>
        <p className="so-text-muted mb-0" role="status" aria-busy="true">{preparing ? FIX_COPY.preparing : 'Loading…'}</p>
      </Card>
    );
  }

  const fix: FixRecommendation = fixQ.data;
  const p = fix.problem;
  const presentation = fix.presentation ?? 'ReviewBeforeUse';
  const mark = fix.reviewMark && fix.reviewMark.state === 'MarkedForReview' ? fix.reviewMark : null;
  const examples = fix.codeExamples ?? [];
  const guidanceOnly = fix.fixType === 'GuidanceOnly';
  const backTo = (location.state as { from?: string } | null)?.from ?? fixCenterPath();
  const title = p?.title ?? fix.ruleCode;
  const showEvidence = evidenceOpen ?? wide;

  return (
    <>
      <nav aria-label="Breadcrumb" className="so-a11y-crumbs so-small">
        <ol>
          <li><Link to={backTo}>{FIX_COPY.nav}</Link></li>
          <li><Link to={fixGroupPath(fix.ruleCode)}>{title}</Link></li>
          <li aria-current="page">{pageLabel(p?.url, p?.websiteName)}</li>
        </ol>
      </nav>

      <div className="so-fix-layout">
        <FixSectionNav active={active} onPick={setActive} />

        <div className="so-fix-sections">
          {/* 1 Problem */}
          <Card>
            <section aria-labelledby="fix-problem">
              <SectionHeading n={1} id="fix-problem">Problem</SectionHeading>
              <h1 className="so-fix-title">{title}</h1>
              <div className="so-fix__head">
                {p && <SeverityBadge severity={p.severity} />}
                {p && <ChangeStatusChip status={p.changeStatus} />}
                {mark && <ReviewMarkChip mark={mark} />}
              </div>
              {p && (
                <p className="mb-2">
                  {p.websiteName}
                  {p.url && (
                    <>
                      {' · '}<PageUrl url={p.url} />
                      {isSafeExternalPageUrl(p.url) && <CopyButton text={p.url} label="Copy URL" done="URL copied" />}
                    </>
                  )}
                </p>
              )}
              {p?.description && <p>{p.description}</p>}
              {fix.isCurrent === false && <Alert variant="info">{FIX_COPY.notCurrent}</Alert>}
            </section>
          </Card>

          {/* 2 Impact */}
          <Card>
            <section aria-labelledby="fix-impact">
              <SectionHeading n={2} id="fix-impact">Impact</SectionHeading>
              <p className="so-fix-impact">{fix.impact}</p>
            </section>
          </Card>

          {/* 3 Evidence */}
          <Card>
            <section aria-labelledby="fix-evidence">
              <SectionHeading n={3} id="fix-evidence">Evidence</SectionHeading>
              {fix.evidence && <p>{fix.evidence.summary}</p>}
              <Button type="button" aria-expanded={showEvidence} onClick={() => setEvidenceOpen(!showEvidence)}>
                {showEvidence ? 'Hide evidence' : 'Show evidence'}
              </Button>
              {showEvidence && (
                <div className="so-fix-evidence">
                  {evidenceQ.data && <EvidenceRenderer problem={evidenceQ.data} />}
                  {!evidenceQ.data && evidenceQ.loading && <p className="so-text-muted">Loading…</p>}
                  {evidenceQ.error != null && <p className="text-danger">{toErrorMessage(evidenceQ.error)}</p>}
                </div>
              )}
            </section>
          </Card>

          {/* 4 Fix */}
          <Card>
            <section aria-labelledby="fix-fix">
              <SectionHeading n={4} id="fix-fix">Fix</SectionHeading>
              <ConfidencePanel fix={fix} />
              {mark && <ReviewMarkPanel mark={mark} onEdit={() => setDialog('mark')} onClear={() => setDialog('clear')} />}

              <FixSteps steps={fix.steps ?? []} />
              {guidanceOnly ? (
                <>
                  <p className="so-text-muted">{FIX_COPY.guidanceOnly}</p>
                  <p className="so-text-muted so-small">{FIX_COPY.reviewAlways}</p>
                </>
              ) : examples.length > 0 ? (
                <FixExamples examples={examples} presentation={presentation} context={{ source: src, findingId: fix.findingId, recommendationId: fix.id }} />
              ) : (
                <p className="so-text-muted so-small">{FIX_COPY.reviewAlways}</p>
              )}

              {!guidanceOnly && <OtherElementsList count={fix.otherElementsCount ?? 0} selectors={fix.otherElementSelectors ?? []} />}
              <BeforeAfterFacts templateKey={fix.templateKey} meta={fix.beforeAfterMetadata} />
              <FixReferences references={fix.references ?? []} />

              {/* DG-FIX-002: verification button, progress, result and history sit directly above the actions bar. */}
              <VerifyFixPanel
                source={src}
                findingId={id!}
                workflowStatus={evidenceQ.data?.status}
                ruleTitle={title}
                pageUrl={p?.url}
                disclaimer={src === 'Accessibility' ? fix.disclaimer : null}
                passedActions={
                  <>
                    <Link to={`/problems/${source}/${id}`} className="so-finding__link">View problem</Link>
                    <Link to={backTo} className="so-finding__link">Back to Fix Center</Link>
                  </>
                }
              />
              <div className="so-fix__actions so-fix-actionsbar">
                {mark ? (
                  <>
                    <Button type="button" onClick={() => setDialog('mark')}>{FIX_COPY.editReview}</Button>
                    {mark.callerCanClear && <Button type="button" onClick={() => setDialog('clear')}>{FIX_COPY.clearReview}</Button>}
                  </>
                ) : (
                  <Button type="button" onClick={() => setDialog('mark')}>{FIX_COPY.markButton}</Button>
                )}
                <Link to={`/problems/${source}/${id}`} className="so-finding__link">View full problem details</Link>
                <Link to={backTo} className="so-finding__link">Back to Fix Center</Link>
              </div>
            </section>
          </Card>

          <Card><FixActivityList source={src} id={id!} /></Card>

          <footer className="so-small so-text-muted">
            {fix.disclaimer && <A11yDisclaimer text={fix.disclaimer} footer />}
            <p className="mb-0">
              Suggested fix generated {formatDate(fix.generatedAt)}
              {fix.templateKey ? ` · template ${fix.templateKey} v${fix.templateVersion ?? 1}` : ''}
              {' · '}{presentationView(presentation).label}
            </p>
          </footer>
        </div>
      </div>

      <div className="visually-hidden" role="status" aria-live="polite">{announcement}</div>

      {dialog === 'mark' && (
        <ReviewMarkDialog
          source={src}
          findingId={id!}
          existing={mark}
          onClose={() => setDialog(null)}
          onSaved={() => { setDialog(null); setAnnouncement('Marked for review'); }}
        />
      )}
      {dialog === 'clear' && mark && (
        <ClearReviewDialog
          source={src}
          findingId={id!}
          mark={mark}
          onClose={() => setDialog(null)}
          onCleared={() => { setDialog(null); setAnnouncement('Review cleared'); }}
        />
      )}
    </>
  );
}
