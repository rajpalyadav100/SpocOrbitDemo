import type { SmIssueDetail } from '../../../types/sitemap';
import { formatDateTimeLong, formatNumber } from '../lib';
import { Facts, dash } from '../contentQuality/IssueDetailPanels';
import { severityClass } from '../metadata/lib';
import { ExternalUrl } from './SitemapTabs';

// FE-ON-008: the Sitemap Issue Detail panels. Everything shown is backend data; evidence the backend did not send is not shown.

const EVIDENCE_LIMIT = 10;

/** The evidence the backend sends: the XML error message or the comparison evidence of the first affected URL, and the first affected URLs. */
export function EvidencePanel({ d }: { d: SmIssueDetail }) {
  const sample = d.affectedUrls.slice(0, EVIDENCE_LIMIT);
  if (!d.evidence && !d.sitemapUrl && sample.length === 0) {
    return <div className="so-empty"><div className="so-empty__title">No evidence available</div><div className="so-text-muted">The backend returned no evidence for this issue.</div></div>;
  }
  return (
    <div>
      <Facts rows={[['Sitemap URL', d.sitemapUrl ? <ExternalUrl key="s" url={d.sitemapUrl} /> : dash(null)], ['Evidence', d.evidence ? <code key="e">{d.evidence}</code> : dash(null)]]} />
      {sample.length > 0 && (
        <>
          <h4 className="so-small so-li__section mt-3">Examples</h4>
          <ul className="so-cq-evidence-list" aria-label="Evidence examples">
            {sample.map((a) => (
              <li key={`${a.url}|${a.evidence}`} className="so-cq-evidence">
                <Facts rows={[['Affected URL', <ExternalUrl key="u" url={a.url} />], ['Sitemap URL', <ExternalUrl key="s" url={a.sitemapUrl} />], ['Validation evidence', dash(a.evidence)]]} />
              </li>
            ))}
          </ul>
          {d.totalAffected > sample.length && <p className="so-text-muted so-small mt-2 mb-0">Showing {sample.length} of {formatNumber(d.totalAffected)} affected URLs.</p>}
        </>
      )}
    </div>
  );
}

/** Detection (what the rule finds, and in which audit) and recommendation (what to do) are separate sections, as the backend keeps them separate. */
export function RuleDetailsTab({ d }: { d: SmIssueDetail }) {
  const i = d.issue;
  return (
    <div>
      <section aria-labelledby="sm-rule-detection">
        <h4 id="sm-rule-detection" className="so-small so-li__section">Detection rule</h4>
        <Facts
          rows={[
            ['Rule code', i.ruleCode],
            ['Rule name', i.ruleName],
            ['Rule description', d.description],
            ['Severity', <span key="s" className={severityClass(i.severity)}>{i.severity}</span>],
            ['Rule version', i.ruleVersion],
            ['Evaluated', d.auditedAt ? formatDateTimeLong(d.auditedAt) : dash(null)],
          ]}
        />
      </section>
      <section aria-labelledby="sm-rule-recommendation" className="so-li__recommendation">
        <h4 id="sm-rule-recommendation" className="so-small so-li__section">Recommended correction</h4>
        <p className="mb-0">{d.recommendation}</p>
      </section>
    </div>
  );
}

/** The backend returns this audit's snapshot only, so the history is this run's detection dates. */
export function IssueHistoryTab({ d, auditCode }: { d: SmIssueDetail; auditCode: string }) {
  const i = d.issue;
  return (
    <div>
      <Facts rows={[['Audit run', auditCode], ['First detected', i.firstDetectedAt ? formatDateTimeLong(i.firstDetectedAt) : dash(null)], ['Last detected', i.lastDetectedAt ? formatDateTimeLong(i.lastDetectedAt) : dash(null)]]} />
      <p className="so-text-muted so-small mt-3 mb-0">Earlier audit runs of this rule are not provided by the backend.</p>
    </div>
  );
}

