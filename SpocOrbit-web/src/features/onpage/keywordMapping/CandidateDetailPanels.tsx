import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { Dialog } from '../../../components/Dialog';
import { Check, CircleCheck, EyeOff, Info, Lightbulb, ListChecks, TriangleAlert, Wrench } from '../../../components/icons';
import type { KmCandidate, KmCompetingPage, KmEvidence, KmSignal } from '../../../types/keywordMapping';
import { formatNumber, pagePath } from '../lib';
import { Facts, dash } from '../contentQuality/IssueDetailPanels';
import { Chip, Clip, UrlCell } from '../metadata/MdTable';
import { safeHttpUrl } from '../pageFacts/lib';
import { insightTone } from '../structuredData/lib';
import type { CandidateStatusApi } from './useKeywordMappingActions';
import { kmLabel, percentText } from './lib';

// FE-ON-010.5: the Candidate Detail panels. Everything shown is backend data. Missing evidence (nothing returned) and unavailable data (the backend could not
// evaluate it) are worded differently, and nothing here presents a candidate as a confirmed ranking penalty.

export function CandidateSummaryCards({ c }: { c: KmCandidate }) {
  const cards: Array<[string, string]> = [
    ['Target keyword', c.keyword],
    ['Search intent', c.intent ?? 'Unavailable'],
    ['Competing pages', formatNumber(c.competingPages)],
    ['Content similarity', percentText(c.similarity)],
    ['Impact level', c.impact ?? 'Unavailable'],
  ];
  return (
    <Card>
      <ul className="so-md__kpis" aria-label="Candidate summary">
        {cards.map(([label, value]) => <li key={label}><span className="so-md__kpi-value">{value}</span><span className="so-md__kpi-label">{label}</span></li>)}
      </ul>
    </Card>
  );
}

export function CompetingPagesCard({ pages }: { pages: KmCompetingPage[] }) {
  return (
    <Card>
      <h3 className="so-card__title">Competing Pages</h3>
      {pages.length === 0 ? (
        <div className="so-empty"><div className="so-empty__title">No competing pages returned</div><div className="so-text-muted">The backend returned no pages for this candidate.</div></div>
      ) : (
        <div className="so-table-scroll">
          <table className="so-table so-md__table" aria-label="Competing pages">
            <thead>
              <tr><th scope="col">Page URL</th><th scope="col">Mapping</th><th scope="col">Content Signals</th><th scope="col">Ranking Position</th><th scope="col">Actions</th></tr>
            </thead>
            <tbody>
              {pages.map((p) => {
                const href = safeHttpUrl(p.url);
                const signals = [p.wordCount !== null ? `${formatNumber(p.wordCount)} words` : null, p.similarity !== null ? `${percentText(p.similarity)} similar` : null].filter(Boolean);
                return (
                  <tr key={p.crawlPageId}>
                    <td><UrlCell url={p.url} path={pagePath(p.url)} /></td>
                    <td><Chip value={p.mapping} /></td>
                    <td>{signals.length > 0 ? signals.join(' · ') : <span className="so-text-muted">Unavailable</span>}</td>
                    <td>{p.rankingPosition !== null ? `#${formatNumber(p.rankingPosition)}` : <span className="so-text-muted">Unavailable</span>}</td>
                    <td>
                      <span className="so-pf__actions">
                        {href && <a href={href} target="_blank" rel="noopener noreferrer" aria-label={`View page ${pagePath(p.url)} in a new tab`}>View page</a>}
                      </span>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </Card>
  );
}

const TONE_ICON = { success: CircleCheck, warning: TriangleAlert, info: Info } as const;

function SignalRow({ s }: { s: KmSignal }) {
  if (!s.available) {
    return <li className="so-km__signal so-km__signal--unavailable"><Info size={18} aria-hidden="true" /><span><strong>Not available:</strong> {s.message}</span></li>;
  }
  const Icon = TONE_ICON[insightTone(s.level)];
  return <li className="so-km__signal"><Icon size={18} aria-hidden="true" /><span>{s.message}</span></li>;
}

interface EvidenceState {
  data: KmEvidence | null;
  loading: boolean;
  error: string | null;
  reload: (silent?: boolean) => void;
}

export function SignalsCard({ evidence }: { evidence: EvidenceState }) {
  const signals = evidence.data?.signals ?? [];
  return (
    <Card>
      <h3 className="so-card__title">Analysis &amp; Signals</h3>
      {evidence.loading && !evidence.data && <div className="so-skeleton" role="status" aria-label="Loading signals" />}
      {evidence.error && <Alert variant="error">{evidence.error} <Button type="button" onClick={() => evidence.reload()}>Retry</Button></Alert>}
      {evidence.data && signals.length === 0 && <p className="so-text-muted mb-0">No evidence signals were found for this candidate.</p>}
      {signals.length > 0 && <ul className="so-km__signals" aria-label="Analysis signals">{signals.map((s) => <SignalRow key={s.key} s={s} />)}</ul>}
    </Card>
  );
}

export function ComparisonCard({ evidence }: { evidence: EvidenceState }) {
  const cmp = evidence.data?.comparison ?? null;
  return (
    <Card>
      <h3 className="so-card__title">Content Comparison (Key Sections)</h3>
      {evidence.loading && !evidence.data && <div className="so-skeleton" role="status" aria-label="Loading content comparison" />}
      {evidence.data && !cmp && <div className="so-empty"><div className="so-empty__title">No comparison evidence</div><div className="so-text-muted">The backend returned no content comparison for this candidate.</div></div>}
      {cmp && (
        <div className="so-table-scroll">
          <table className="so-table so-md__table" aria-label="Content comparison">
            <thead>
              <tr>
                <th scope="col">Section</th>
                {cmp.pages.map((u, i) => <th key={`${u}|${i}`} scope="col">Page {i + 1} ({pagePath(u)})</th>)}
              </tr>
            </thead>
            <tbody>
              {cmp.rows.map((r) => (
                <tr key={r.section}>
                  <th scope="row">{r.section}</th>
                  {cmp.pages.map((u, i) => <td key={`${u}|${i}`}>{r.values[i] ? <Clip text={r.values[i]} max={260} /> : <span className="so-text-muted">Not available</span>}</td>)}
                </tr>
              ))}
              <tr>
                <th scope="row">Content similarity</th>
                <td colSpan={Math.max(1, cmp.pages.length)}>{percentText(cmp.similarity)}</td>
              </tr>
            </tbody>
          </table>
        </div>
      )}
    </Card>
  );
}

export function RecommendationsCard({ items }: { items: string[] }) {
  return (
    <Card>
      <h3 className="so-card__title"><Lightbulb size={18} /> Recommended Actions</h3>
      {items.length === 0 ? <p className="so-text-muted mb-0">No recommendations were returned for this candidate.</p> : <ul className="so-km__recs" aria-label="Recommended actions">{items.map((t) => <li key={t}>{t}</li>)}</ul>}
      <p className="so-text-muted so-small mt-2 mb-0">These are suggestions to review. SpocOrbit never merges pages or changes content, canonical URLs or publishing for you.</p>
    </Card>
  );
}

export function CandidateFacts({ c, auditCode }: { c: KmCandidate; auditCode: string }) {
  return (
    <Facts
      rows={[
        ['Status', <Chip key="s" value={c.status} label={kmLabel(c.status)} />],
        ['Audit Run', auditCode],
        ['First detected', c.firstDetectedAt ? new Date(c.firstDetectedAt).toLocaleString('en-GB') : dash(null)],
        ['Last detected', c.lastDetectedAt ? new Date(c.lastDetectedAt).toLocaleString('en-GB') : dash(null)],
      ]}
    />
  );
}

/** Mark as Reviewed and Ignore This Run call the status API (the page reloads the candidate after success). Create Fix Task opens the existing Fix Center. */
export function CandidateQuickActions({ c, canWrite, statusApi, fixTo }: { c: KmCandidate; canWrite: boolean; statusApi: CandidateStatusApi; fixTo: string }) {
  const [confirming, setConfirming] = useState(false);
  const busy = statusApi.busyId === c.id;
  const closed = c.status === 'Resolved';
  const ignore = async () => {
    await statusApi.change(c.id, 'Dismissed');
    setConfirming(false);
  };
  return (
    <Card>
      <h3 className="so-card__title"><Wrench size={18} /> Quick Actions</h3>
      {!canWrite && <p className="so-text-muted so-small">You do not have permission to change this candidate.</p>}
      <div className="so-md__quick">
        {canWrite && <Button variant="primary" disabled={busy || closed || c.status === 'InReview'} onClick={() => void statusApi.change(c.id, 'InReview')}><Check size={16} />{busy ? 'Saving…' : 'Mark as Reviewed'}</Button>}
        {canWrite && <Button disabled={busy || closed || c.status === 'Dismissed'} onClick={() => setConfirming(true)}><EyeOff size={16} />Ignore This Run</Button>}
        {canWrite && <Link to={fixTo} className="btn so-btn" title="Opens Fix Center"><ListChecks size={16} /> Create Fix Task</Link>}
      </div>
      {canWrite && <p className="so-text-muted so-small mt-2 mb-0">Nothing on your website is changed by these actions.</p>}
      {confirming && (
        <Dialog title={`Ignore “${c.keyword}” for this run?`} onClose={busy ? () => undefined : () => setConfirming(false)}>
          <p>The candidate is marked as ignored in SpocOrbit. Your website content is not changed.</p>
          <div className="so-dialog__foot">
            <Button variant="primary" onClick={() => void ignore()} disabled={busy}>{busy ? 'Saving…' : 'Ignore candidate'}</Button>
            <Button onClick={() => setConfirming(false)} disabled={busy}>Cancel</Button>
          </div>
        </Dialog>
      )}
    </Card>
  );
}
