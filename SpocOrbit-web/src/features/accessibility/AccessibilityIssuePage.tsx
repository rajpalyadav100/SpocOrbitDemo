import { useEffect, useRef, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { fetchWebsites } from '../websites/websitesSlice';
import { PageHeader } from '../../components/PageHeader';
import { Card } from '../../components/Card';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { toErrorMessage } from '../../api/client';
import { getA11yFinding, updateA11yFindingStatus } from '../../api/a11yApi';
import { VerifyFixPanel } from '../verification/VerifyFixPanel';
import { WorkflowStatusChip } from '../verification/VerifiedFixedChip';
import { VERIFY_COPY } from '../verification/copy';
import { isVerificationRequired } from '../verification/lib';
import type { A11yFindingDetail, FindingStatus } from '../../types/a11y';
import { A11Y_COPY, a11yCheckedWith, a11yTruncated } from './copy';
import { accessibilityPath, isGuid } from './lib/filters';
import { formatTarget } from './lib/format';
import { problemFixPath } from '../fixes/lib/routes';
import {
  A11yBreadcrumb, A11yDisclaimer, CodeSnippet, CopyButton, FixGuidanceLinks, PageUrl, ReviewTypeChip, sevClass,
} from './components';

const FIX_HEADING = /^fix (any|all) of the following:?$/i;

function httpStatus(e: unknown): number | undefined {
  return (e as { response?: { status?: number } })?.response?.status;
}

/** Issue detail (DG-A11Y-001). Customer HTML is rendered as text only. */
export function AccessibilityIssuePage() {
  const { websiteId, findingId } = useParams();
  const dispatch = useAppDispatch();
  const navigate = useNavigate();
  const location = useLocation();
  const websites = useAppSelector((s) => s.websites.items);
  const orgId = useAppSelector((s) => s.auth.user?.organizationId);

  const [finding, setFinding] = useState<A11yFindingDetail | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [notFound, setNotFound] = useState(false);
  const [retry, setRetry] = useState(0);
  const [busy, setBusy] = useState(false);
  const [actionMessage, setActionMessage] = useState<string | null>(null);

  const initialOrg = useRef(orgId);
  useEffect(() => {
    if (initialOrg.current !== orgId) navigate('/websites', { replace: true });
  }, [orgId, navigate]);

  useEffect(() => {
    void dispatch(fetchWebsites());
  }, [dispatch]);

  useEffect(() => {
    if (!isGuid(websiteId) || !isGuid(findingId)) return;
    setLoading(true);
    setError(null);
    getA11yFinding(websiteId, findingId)
      .then(setFinding)
      .catch((e) => (httpStatus(e) === 404 ? setNotFound(true) : setError(toErrorMessage(e))))
      .finally(() => setLoading(false));
  }, [websiteId, findingId, retry]);

  if (!isGuid(websiteId) || !isGuid(findingId) || notFound) {
    return (
      <>
        <PageHeader eyebrow="Accessibility" title="Issue" />
        <Card>
          <div className="so-empty">
            <div className="so-empty__title">Not found</div>
            <div className="so-text-muted">{A11Y_COPY.notFound}</div>
            <Link to="/websites">Back to websites</Link>
          </div>
        </Card>
      </>
    );
  }

  const backTo = (location.state as { from?: string } | null)?.from ?? accessibilityPath(websiteId);
  const websiteName = websites.find((w) => w.id === websiteId)?.name;

  const setStatus = async (status: FindingStatus) => {
    setBusy(true);
    setActionMessage(null);
    try {
      await updateA11yFindingStatus(websiteId, findingId, status);
      setFinding((f) => (f ? { ...f, status } : f));
    } catch (e) {
      setActionMessage(isVerificationRequired(e) ? VERIFY_COPY.required : toErrorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <A11yBreadcrumb
        websiteId={websiteId}
        websiteName={websiteName}
        trail={[{ to: backTo, label: 'Accessibility' }, { label: finding?.rule.title ?? 'Issue' }]}
      />
      <p><Link to={backTo}>← Back to issues</Link></p>

      {loading && <p className="so-text-muted">Loading issue…</p>}
      {error && (
        <Alert variant="error">
          {error} <Button type="button" onClick={() => setRetry((n) => n + 1)}>Try again</Button>
        </Alert>
      )}

      {finding && (
        <>
          <PageHeader eyebrow="Accessibility" title={finding.rule.title} />
          <Card>
            <p className="so-a11y-meta">
              <span className={sevClass(finding.severity)}>{finding.severity}</span>{' '}
              <ReviewTypeChip reviewType={finding.reviewType} />{' '}
              <span className="so-badge so-status"><WorkflowStatusChip status={finding.status} /></span>
            </p>
            <p className="so-text-muted">
              {[
                finding.rule.wcagCriteria.length ? `WCAG ${finding.rule.wcagCriteria.join(', ')}` : null,
                finding.rule.wcagLevel && finding.rule.wcagLevel !== 'BestPractice' ? `Level ${finding.rule.wcagLevel}` : null,
                finding.rule.principle,
              ].filter(Boolean).join(' · ')}
            </p>
            {finding.rule.isBestPractice && <p className="so-text-muted">{A11Y_COPY.bestPractice}</p>}

            <h3 className="so-card__title">Affected page</h3>
            <p>
              <PageUrl url={finding.url} />{' '}
              <CopyButton text={finding.url} label="Copy URL" done="URL copied" />
            </p>

            {finding.reviewType === 'NeedsReview' && <Alert variant="info">{A11Y_COPY.detailNeedsReview}</Alert>}

            <h3 className="so-card__title">Why it matters</h3>
            <p>{finding.rule.description}</p>

            <div className="so-finding__buttons">
              <Button type="button" disabled={busy || finding.status === 'Ignored'} onClick={() => setStatus('Ignored')}>Ignore</Button>
            </div>
            {actionMessage && <p className="so-small" role="status">{actionMessage}</p>}
            <VerifyFixPanel
              source="Accessibility"
              findingId={findingId}
              workflowStatus={finding.status}
              ruleTitle={finding.rule.title}
              pageUrl={finding.url}
              disclaimer={finding.disclaimer}
              onFinished={() => setRetry((n) => n + 1)}
            />
          </Card>

          <Card>
            <h3 className="so-card__title">Affected elements ({finding.elementCount})</h3>
            <ol className="so-a11y-elements">
              {finding.elements.map((el, i) => (
                <li key={i} className="so-a11y-element">
                  <h4 className="so-a11y-element__title">Element {i + 1} of {finding.elementCount}</h4>
                  <div className="so-small so-text-muted">CSS selector</div>
                  <p>
                    <code className="so-a11y-selector">{formatTarget(el.target)}</code>{' '}
                    <CopyButton text={formatTarget(el.target)} label="Copy selector" done="Selector copied" />
                  </p>
                  <div className="so-small so-text-muted">HTML</div>
                  <CodeSnippet html={el.html} />
                  {el.failureSummary && (
                    <div className="so-a11y-failure">
                      {el.failureSummary.split('\n').filter((l) => l.trim()).map((line, j) =>
                        FIX_HEADING.test(line.trim())
                          ? <h5 key={j} className="so-a11y-failure__head">{line.trim()}</h5>
                          : <p key={j} className="mb-1">{line.trim()}</p>,
                      )}
                    </div>
                  )}
                </li>
              ))}
            </ol>
            {finding.elementsTruncated && (
              <p className="so-text-muted">{a11yTruncated(finding.elements.length, finding.elementCount)}</p>
            )}
          </Card>

          <Card>
            <h3 className="so-card__title">Fix guidance</h3>
            <FixGuidanceLinks guidance={finding.guidance} fixCenterHref={problemFixPath('Accessibility', finding.findingId)} />
          </Card>

          <A11yDisclaimer text={finding.disclaimer} footer />
          {finding.axeVersion && <p className="so-text-muted so-small">{a11yCheckedWith(finding.axeVersion)}</p>}
        </>
      )}
    </>
  );
}
