import type { OprSummaryData } from '../../../types/onPageReport';
import { formatDateTime, formatNumber, humanizeRuleCode } from '../lib';
import { orNa } from './lib';
import { IssueDistribution, KeyMetrics, ScoreRing, SectionScoreCards } from './ReportVisuals';

/** FE-ON-014-F1.6: summary section. Every figure is the server's value; a missing one (for example the score) reads "Unavailable" and is never shown as 0. */
export function ReportSummaryTab({ summary, ruleSetVersion }: { summary: OprSummaryData; ruleSetVersion: string }) {
  const score = (v: number | null) => orNa(v, (n) => String(Math.round(n * 10) / 10));
  return (
    <div className="so-am__stack">
      <dl className="so-am__facts">
        <div><dt>Website</dt><dd>{summary.websiteName} <span className="so-text-muted">({summary.websiteUrl})</span></dd></div>
        <div><dt>Audit ID</dt><dd>{summary.auditRunId}</dd></div>
        <div><dt>Audit date</dt><dd>{formatDateTime(summary.auditDate)}</dd></div>
        <div><dt>Crawl scope</dt><dd>{orNa(summary.crawlScope)}</dd></div>
        <div><dt>Rule-set version</dt><dd>{orNa(ruleSetVersion)}</dd></div>
      </dl>

      {/* Design gap 4: score ring, key metrics and issue distribution in one row, then one card per section score. */}
      <div className="so-opr__summary-row">
        <ScoreRing summary={summary} />
        <KeyMetrics summary={summary} />
        <IssueDistribution summary={summary} />
      </div>

      {summary.sectionScores && summary.sectionScores.length > 0 && <SectionScoreCards scores={summary.sectionScores} />}

      <section aria-labelledby="opr-cat-h">
        <h4 id="opr-cat-h" className="so-card__title so-small">Category summary</h4>
        {summary.categoryScores.length === 0 ? (
          <p className="so-text-muted mb-0">Category data is not available for this audit.</p>
        ) : (
          <div className="so-table-scroll">
            <table className="so-table" aria-label="Category summary">
              <thead><tr><th scope="col">Category</th><th scope="col">Score</th><th scope="col">Issues</th></tr></thead>
              <tbody>{summary.categoryScores.map((c) => <tr key={c.category}><td>{c.category}</td><td>{score(c.score)}</td><td>{formatNumber(c.issueCount)}</td></tr>)}</tbody>
            </table>
          </div>
        )}
      </section>

      <section aria-labelledby="opr-rec-h">
        <h4 id="opr-rec-h" className="so-card__title so-small">Key recommendations</h4>
        {summary.keyRecommendations.length === 0 ? (
          <p className="so-text-muted mb-0">No recommendations were included.</p>
        ) : (
          <div className="so-table-scroll">
            <table className="so-table" aria-label="Key recommendations">
              <thead><tr><th scope="col">Rule</th><th scope="col">Fix type</th><th scope="col">Confidence</th></tr></thead>
              <tbody>
                {summary.keyRecommendations.map((r) => (
                  <tr key={r.ruleCode}><td title={r.ruleCode}>{humanizeRuleCode(r.ruleCode)}</td><td>{orNa(r.fixType)}</td><td>{orNa(r.confidence)}</td></tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {summary.limitations.length > 0 && (
        <section aria-labelledby="opr-lim-h">
          <h4 id="opr-lim-h" className="so-card__title so-small">Audit limitations</h4>
          <ul>{summary.limitations.map((r) => <li key={r}>{r}</li>)}</ul>
        </section>
      )}
    </div>
  );
}
