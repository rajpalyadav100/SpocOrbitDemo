import { Link } from 'react-router-dom';
import { getProblemDetail } from '../../api/problemsApi';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Drawer } from '../../components/Drawer';
import type { Problem } from '../../types/problems';
import { problemFixPath } from '../fixes/lib/routes';
import { formatDateTimeLong, humanizeRuleCode } from '../onpage/lib';
import { useRequest } from '../onpage/pageFacts/hooks';
import { safeHttpUrl } from '../onpage/pageFacts/lib';
import { categoryLabel, type ListStatusChange } from './seoIssuesLib';
import { SeoAiSuggestion } from './SeoAiSuggestion';
import { SeoFindingSeverityBadge, SeoFindingStatusBadge } from './SeoFindingBadges';

interface Props {
  finding: Problem;
  canManage: boolean;
  onClose: () => void;
  onChangeStatus: (finding: Problem, status: ListStatusChange) => void;
}

const DETECTED_LABEL = { Detected: 'Detected', NotDetected: 'Not detected', NotChecked: 'Not checked' } as const;

/**
 * FE-ON-016: finding detail drawer. Everything shown comes from GET /v1/problems/Seo/{id}; nothing is invented, so a missing
 * field is shown as unavailable. The API has no recommendation field, so guidance links and Fix Center are offered instead.
 */
export function SeoFindingDetail({ finding, canManage, onClose, onChangeStatus }: Props) {
  const detail = useRequest(`seo-finding|${finding.id}`, (signal) => getProblemDetail('Seo', finding.id, signal));
  const d = detail.data;
  const f = d ?? finding;
  const href = safeHttpUrl(f.url);
  const evidence = d?.evidence || d?.evidenceJson || null;
  const next: ListStatusChange | null = finding.status === 'Open' ? 'Ignored' : finding.status === 'Ignored' ? 'Open' : null;

  return (
    <Drawer title={`${finding.ruleCode} – ${humanizeRuleCode(finding.ruleCode)}`} onClose={onClose}>
      <div className="so-fnd__detail">
        {detail.loading && !d && <div className="so-skeleton" role="status" aria-label="Loading finding details" />}
        {detail.error && <Alert variant="error">{detail.error} <Button type="button" onClick={() => detail.reload()}>Retry</Button></Alert>}

        <dl className="so-fnd__facts">
          <dt>Severity</dt><dd><SeoFindingSeverityBadge severity={f.severity} /></dd>
          <dt>Category</dt><dd>{categoryLabel(f.category)}</dd>
          <dt>Status</dt><dd><SeoFindingStatusBadge status={f.problemStatus} /></dd>
          <dt>Website</dt><dd>{f.websiteName}</dd>
          <dt>Affected page</dt>
          <dd className="so-fnd__wrap">
            {href ? <a href={href} target="_blank" rel="noopener noreferrer">{f.url}<span className="visually-hidden"> (opens in a new tab)</span></a> : f.url}
          </dd>
          <dt>First detected</dt><dd>{formatDateTimeLong(f.firstSeenAt)}</dd>
          <dt>Last detected</dt><dd>{formatDateTimeLong(f.lastSeenAt)}</dd>
        </dl>

        <h3 className="so-fnd__h">Suggested fix</h3>
        <p className="so-fnd__wrap">{f.description || 'No description available.'}</p>
        <SeoAiSuggestion websiteId={finding.websiteId} findingId={finding.id} ruleCode={finding.ruleCode} />

        <h3 className="so-fnd__h">Evidence</h3>
        {detail.loading && !d ? <p className="so-text-muted">Loading…</p>
          : evidence ? <pre className="so-fnd__evidence" tabIndex={0}>{evidence}</pre>
          : <p className="so-text-muted">No evidence was returned for this finding.</p>}

        {/* The rule block only shows what adds to the sections above: a real title, a different description, or tags. */}
        {d?.rule && (d.rule.title !== d.rule.ruleCode || (d.rule.description && d.rule.description !== f.description) || d.rule.tags?.length > 0) && (
          <>
            <h3 className="so-fnd__h">Rule information</h3>
            {d.rule.title !== d.rule.ruleCode && <p className="mb-1"><strong>{d.rule.title}</strong> ({d.rule.ruleCode})</p>}
            {d.rule.description && d.rule.description !== f.description && <p className="so-fnd__wrap">{d.rule.description}</p>}
            {d.rule.tags?.length > 0 && <p className="so-text-muted">Tags: {d.rule.tags.join(', ')}</p>}
          </>
        )}

        {d?.guidance && (d.guidance.links.length > 0 || d.guidance.fixCenterAvailable) && (
          <>
            <h3 className="so-fnd__h">Guidance</h3>
            <ul className="so-fnd__list">
              {d.guidance.links.map((l) => (
                safeHttpUrl(l.url) && <li key={l.url}><a href={safeHttpUrl(l.url)!} target="_blank" rel="noopener noreferrer">{l.title}</a></li>
              ))}
              {d.guidance.fixCenterAvailable && <li><Link to={problemFixPath('Seo', finding.id)}>Open guided fix in Fix Center</Link></li>}
            </ul>
          </>
        )}

        {d?.history && d.history.length > 0 && (
          <>
            <h3 className="so-fnd__h">Detection history</h3>
            <div className="so-table-scroll">
              <table className="so-table" aria-label="Detection history by crawl">
                <thead><tr><th scope="col">Crawl job</th><th scope="col">Completed</th><th scope="col">Result</th></tr></thead>
                <tbody>
                  {d.history.map((h) => (
                    <tr key={h.crawlJobId}>
                      <td className="so-fnd__wrap">{h.crawlJobId}</td>
                      <td>{formatDateTimeLong(h.completedAt)}</td>
                      <td>{DETECTED_LABEL[h.detected] ?? h.detected}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}

        <div className="so-fnd__detail-actions">
          <Link to={`/problems/Seo/${finding.id}`} className="btn so-btn">Open full problem detail</Link>
          {canManage && next && (
            <Button type="button" variant={next === 'Ignored' ? 'default' : 'primary'} onClick={() => onChangeStatus(finding, next)}>
              {next === 'Ignored' ? 'Ignore finding' : 'Reopen finding'}
            </Button>
          )}
        </div>
      </div>
    </Drawer>
  );
}
