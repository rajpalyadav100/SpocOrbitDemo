import { Link } from 'react-router-dom';
import type { ComponentType } from 'react';
import { Alert } from '../../../components/Alert';
import type { ProblemDetail, ProblemHistoryPoint } from '../../../types/problems';
import { CodeSnippet, CopyButton, PageUrl } from '../../accessibility/components';
import { isAllowedGuidanceUrl, isSafeExternalPageUrl } from '../../accessibility/lib/format';
import type { A11yAffectedElement } from '../../../types/a11y';
import { PROBLEM_COPY } from '../copy';
import { formatDate, tagLabel } from '../lib/labels';

// DG-PROB-001 FE: the pieces of the problem detail page that are specific to this story.

/** Evidence renderers by `evidenceType`. HTML is always shown as text (CodeSnippet), never as markup. */
function A11yEvidence({ problem }: { problem: ProblemDetail }) {
  let elements: A11yAffectedElement[] = [];
  let truncated = false;
  try {
    const parsed = problem.evidenceJson ? (JSON.parse(problem.evidenceJson) as { elements?: A11yAffectedElement[]; elementsTruncated?: boolean }) : {};
    elements = Array.isArray(parsed.elements) ? parsed.elements : [];
    truncated = !!parsed.elementsTruncated;
  } catch {
    elements = [];
  }
  if (elements.length === 0) return <p className="so-text-muted">No element details were stored for this problem.</p>;
  return (
    <>
      <ol className="so-a11y-elements">
        {elements.map((el, i) => (
          <li key={i} className="so-a11y-element">
            <div className="so-text-muted so-small">Selector</div>
            <code className="so-a11y-selector">{Array.isArray(el.target) ? el.target.join(' › ') : String(el.target ?? '')}</code>
            <CopyButton text={Array.isArray(el.target) ? el.target.join(' ') : ''} label="Copy selector" done="Selector copied" />
            {el.html && <CodeSnippet html={el.html} />}
            {el.failureSummary && <pre className="so-a11y-failure">{el.failureSummary}</pre>}
          </li>
        ))}
      </ol>
      {truncated && <p className="so-text-muted so-small">Only some of the affected elements are shown.</p>}
    </>
  );
}

function SeoEvidence({ problem }: { problem: ProblemDetail }) {
  if (!problem.evidence && !problem.selector) return <p className="so-text-muted">No evidence was recorded for this problem.</p>;
  return (
    <>
      {problem.selector && <code className="so-a11y-selector">{problem.selector}</code>}
      {problem.evidence && <CodeSnippet html={problem.evidence} />}
    </>
  );
}

const EVIDENCE_RENDERERS: Record<string, ComponentType<{ problem: ProblemDetail }>> = {
  'a11y.v1': A11yEvidence,
  'seo.v1': SeoEvidence,
};

export function EvidenceRenderer({ problem }: { problem: ProblemDetail }) {
  const type = problem.evidenceType ?? (problem.source === 'Seo' ? 'seo.v1' : 'a11y.v1');
  const Renderer = EVIDENCE_RENDERERS[type];
  if (!Renderer) {
    // Report the type name only, never evidence content.
    console.warn(`problems: unknown evidence type "${type}"`);
    return <p className="so-text-muted">{PROBLEM_COPY.evidenceUnknown}</p>;
  }
  return <Renderer problem={problem} />;
}

export function ProblemWhere({ problem }: { problem: ProblemDetail }) {
  return (
    <dl className="so-problem-detail__meta">
      <div>
        <dt className="so-text-muted so-small">Website</dt>
        <dd><Link to="/websites" className="so-finding__link">{problem.websiteName}</Link></dd>
      </div>
      <div>
        <dt className="so-text-muted so-small">Page</dt>
        <dd>
          {problem.url ? (
            <>
              <PageUrl url={problem.url} />
              {isSafeExternalPageUrl(problem.url) && <CopyButton text={problem.url} label="Copy URL" done="URL copied" />}
            </>
          ) : PROBLEM_COPY.wholeSite}
        </dd>
      </div>
    </dl>
  );
}

const DETECTED_TEXT: Record<ProblemHistoryPoint['detected'], { text: string; icon: string }> = {
  Detected: { text: 'Detected', icon: '✖' },
  NotDetected: { text: 'Not detected', icon: '✓' },
  NotChecked: { text: 'Not checked', icon: '?' },
};

export function ProblemHistory({ problem }: { problem: ProblemDetail }) {
  const history = problem.history ?? [];
  return (
    <>
      {history.length === 0 ? (
        <p className="so-text-muted">No scan history yet.</p>
      ) : (
        <ol className="so-a11y-plainlist so-prob-history">
          {history.map((h) => (
            <li key={h.crawlJobId}>
              <span aria-hidden="true">{DETECTED_TEXT[h.detected]?.icon} </span>
              <time dateTime={h.completedAt}>{formatDate(h.completedAt)}</time>: {DETECTED_TEXT[h.detected]?.text ?? h.detected}
            </li>
          ))}
        </ol>
      )}
      <p className="so-text-muted so-small mb-0">
        First seen {formatDate(problem.firstSeenAt)} · Found in {problem.consecutiveCrawls ?? 1} scan{(problem.consecutiveCrawls ?? 1) === 1 ? '' : 's'} in a row
      </p>
    </>
  );
}

export function ProblemGuidance({ problem }: { problem: ProblemDetail }) {
  const guidance = problem.guidance;
  const links = (guidance?.links ?? []).filter((l) => isAllowedGuidanceUrl(l.url));
  const categoryHref = problem.source === 'Seo' ? '/seo' : '/accessibility';
  return (
    <ul className="so-a11y-guidance">
      {links.map((l) => (
        <li key={l.url}>
          <a className="so-finding__link" href={l.url} target="_blank" rel="noopener noreferrer">
            {l.title}<span className="visually-hidden"> (opens in a new tab)</span>
          </a>
        </li>
      ))}
      <li><Link className="so-finding__link" to={categoryHref}>Open in {problem.source === 'Seo' ? 'SEO' : 'Accessibility'} view</Link></li>
    </ul>
  );
}

export function ProblemTags({ tags }: { tags: string[] }) {
  if (tags.length === 0) return null;
  return (
    <ul className="so-a11y-plainlist so-prob-tags" aria-label="Rule tags">
      {tags.map((t) => <li key={t} className="so-badge so-status so-status--confirmed">{tagLabel(t)}</li>)}
    </ul>
  );
}

export function ProblemNotices({ problem }: { problem: ProblemDetail }) {
  return (
    <>
      {problem.isCurrent === false && <Alert variant="info">{PROBLEM_COPY.notCurrent}</Alert>}
      {problem.changeStatus === 'NotRechecked' && (
        <Alert variant="info">{PROBLEM_COPY.notRechecked} <Link to="/websites">View crawl status</Link></Alert>
      )}
      {problem.reviewType === 'NeedsReview' && (
        <Alert variant="info">
          The checker couldn't confirm this automatically. Check these elements by hand: it may or may not be a real barrier.
        </Alert>
      )}
    </>
  );
}
