import { Link, useLocation, useParams, useSearchParams } from 'react-router-dom';
import { Alert } from '../../components/Alert';
import { Card } from '../../components/Card';
import { PageHeader } from '../../components/PageHeader';
import { toErrorMessage } from '../../api/client';
import type { FixPresentation, ReviewRequirement } from '../../types/fixes';
import { ChangeStatusChip, SeverityBadge } from '../problems/components/ProblemChips';
import { FIX_COPY } from './copy';
import { httpStatus, useFixGroup } from './hooks';
import { fixCenterPath, isRuleCode, problemFixPath } from './lib/routes';
import { fixTypeLabel } from './lib/presentation';
import { FixExamples } from './components/FixCodeBlock';
import { ConfidenceChip, FixReferences, FixSteps, ReviewChip } from './components/FixPanels';
import { FixPager } from './components/FixCenterParts';

// FE-FIX-001: rule-level guidance ("fix this once, everywhere") plus the affected problems.

/** Generic examples are never presented as ready to use: a required review stays "example only". */
const examplePresentation = (r: ReviewRequirement): FixPresentation => (r === 'Required' ? 'ManualReviewRequired' : 'ReviewBeforeUse');

export function FixGroupPage() {
  const { ruleCode } = useParams<{ ruleCode: string }>();
  const [sp, setSp] = useSearchParams();
  const location = useLocation();
  const from = (location.state as { from?: string } | null)?.from;
  const websiteId = sp.get('websiteId') ?? undefined;
  const page = Math.max(1, Number(sp.get('page')) || 1);
  const valid = isRuleCode(ruleCode);
  const q = useFixGroup(ruleCode ?? '', websiteId, page, valid);

  const notFound = !valid || (q.error != null && [404, 422].includes(httpStatus(q.error) ?? 0));
  if (notFound) {
    return (
      <>
        <PageHeader eyebrow={FIX_COPY.nav} title="Fix group" />
        <Card>
          <div className="so-empty">
            <div className="so-empty__title">Not found</div>
            <div className="so-text-muted">This fix group doesn't exist in this workspace.</div>
            <Link to={fixCenterPath()} className="so-finding__link">Back to Fix Center</Link>
          </div>
        </Card>
      </>
    );
  }

  const g = q.data;
  const backTo = from ?? fixCenterPath();
  const pageNav = (p: number) => {
    const next = new URLSearchParams(sp);
    next.set('page', String(p));
    setSp(next);
  };
  const path = (u: string | null) => { try { return u ? new URL(u).pathname : 'Whole site'; } catch { return '—'; } };

  return (
    <>
      <nav aria-label="Breadcrumb" className="so-a11y-crumbs so-small">
        <ol>
          <li><Link to={backTo}>{FIX_COPY.nav}</Link></li>
          <li aria-current="page">{g?.ruleTitle ?? ruleCode}</li>
        </ol>
      </nav>

      {q.error != null && !g && <Alert variant="error">{toErrorMessage(q.error)}</Alert>}
      {q.loading && !g && <Card><p className="so-text-muted mb-0" aria-busy="true">Loading…</p></Card>}

      {g && (
        <>
          <Card>
            <h1 className="so-fix-title">{g.ruleTitle}</h1>
            <div className="so-fix__head">
              <span className="so-small">{g.category}</span>
              <span className="so-badge">{fixTypeLabel(g.fixType)}</span>
              <ConfidenceChip band={g.baseConfidenceBand} />
              <ReviewChip requirement={g.defaultReviewRequirement} />
              <span className="so-small">{g.problems.totalCount} problems</span>
            </div>
            <div className="so-fix-banner so-fix-banner--caution" role="note">{FIX_COPY.tip}</div>
          </Card>

          <Card>
            <h2 className="so-card__title">Why it matters</h2>
            <p>{g.impact}</p>
            <h2 className="so-card__title">How to fix</h2>
            <FixSteps steps={g.steps} />
          </Card>

          {g.genericExamples.length > 0 && (
            <Card>
              <h2 className="so-card__title">Examples</h2>
              <FixExamples examples={g.genericExamples} presentation={examplePresentation(g.defaultReviewRequirement)} />
            </Card>
          )}

          {g.references.length > 0 && (
            <Card>
              <h2 className="so-card__title">References</h2>
              <FixReferences references={g.references} />
            </Card>
          )}

          <Card>
            <h2 className="so-card__title">Affected problems</h2>
            <div className="so-table-scroll">
              <table className="so-table" aria-label="Affected problems">
                <thead>
                  <tr>
                    <th scope="col">Website</th><th scope="col">Page</th><th scope="col">Severity</th><th scope="col">Change</th>
                    <th scope="col">Occurrences</th><th scope="col">Review</th>
                  </tr>
                </thead>
                <tbody>
                  {g.problems.items.map((p) => (
                    <tr key={p.findingId}>
                      <td>{p.websiteName}</td>
                      <td><Link to={problemFixPath(p.source, p.findingId)} className="so-finding__link">{path(p.url)}</Link></td>
                      <td><SeverityBadge severity={p.severity} /></td>
                      <td><ChangeStatusChip status={p.changeStatus} /></td>
                      <td>{p.occurrences}</td>
                      <td>{p.markedForReview ? <span className="so-badge so-status so-status--review"><span aria-hidden="true">⚑ </span>Marked for review</span> : '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <FixPager page={g.problems.page} pageSize={g.problems.pageSize} totalCount={g.problems.totalCount} onPage={pageNav} />
          </Card>
        </>
      )}
    </>
  );
}
