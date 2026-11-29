import { Card } from '../../../components/Card';
import { Activity, CalendarClock, GitCompare, Globe, Layers, ShieldCheck, Tag, type IconComponent } from '../../../components/icons';
import type { ProblemChangeStatus, ProblemOverview } from '../../../types/problems';
import { A11yDisclaimer } from '../../accessibility/components';
import { PROBLEM_COPY, acrossWebsites } from '../copy';
import { changeLabel, formatDate, relativeTime } from '../lib/labels';
import { SEVERITIES, type ProblemQuery } from '../lib/problemSearch';

interface Props {
  overview: ProblemOverview | null;
  loading: boolean;
  onApply: (patch: Partial<ProblemQuery>) => void;
}

const CHANGE_CARDS: ProblemChangeStatus[] = ['New', 'Regressed', 'Resolved', 'NotRechecked'];

const CHANGE_GLYPH: Record<string, string> = { New: '+', Regressed: '↓', Resolved: '✓', NotRechecked: '◷' };

// FE-ON-016 (Problems redesign): icon + title row shared by every card.
function CardHead({ icon: Icon, title }: { icon: IconComponent; title: string }) {
  return (
    <div className="so-prob-card__head">
      <span className="so-prob-card__icon"><Icon size={18} /></span>
      <h3 className="so-prob-card__title">{title}</h3>
    </div>
  );
}

/** Summary cards (DG-PROB-001 FE). Every number comes from the API; each count applies its filter. */
export function ProblemSummaryCards({ overview, loading, onApply }: Props) {
  if (loading && !overview) {
    return (
      <div className="so-summary-cards so-prob-cards" aria-busy="true" aria-label="Loading problem summary" role="group">
        {[0, 1, 2, 3, 4].map((i) => <Card key={i} className="so-skeleton so-prob-card"><span className="visually-hidden">Loading…</span></Card>)}
      </div>
    );
  }
  if (!overview) return null;

  const needsReview = overview.needsReviewCount;
  return (
    <>
      <div className="so-summary-cards so-prob-cards" role="group" aria-label="Problem summary" aria-busy={loading}>
        <Card className="so-prob-card">
          <CardHead icon={Layers} title={PROBLEM_COPY.currentCard} />
          <button type="button" className="so-prob-count so-prob-count--big" onClick={() => onApply({ change: [] })}>
            {overview.currentProblemCount.toLocaleString()}
            <span className="visually-hidden"> current problems, show current problems</span>
          </button>
          <p className="so-text-muted so-small mb-0">{acrossWebsites(overview.websitesWithProblems)}</p>
        </Card>

        <Card className="so-prob-card">
          <CardHead icon={Activity} title="By severity" />
          <ul className="so-a11y-plainlist">
            {SEVERITIES.map((s) => (
              <li key={s}>
                <button type="button" className="so-prob-count" onClick={() => onApply({ severity: [s] })}>
                  <span className={`so-prob-dot so-prob-dot--${s.toLowerCase()}`} aria-hidden="true" />
                  {s} <strong>{(overview.bySeverity[s] ?? 0).toLocaleString()}</strong>
                  <span className="visually-hidden"> {s} problems, apply filter</span>
                </button>
              </li>
            ))}
          </ul>
        </Card>

        <Card className="so-prob-card">
          <CardHead icon={GitCompare} title={PROBLEM_COPY.changedCard} />
          <ul className="so-a11y-plainlist">
            {CHANGE_CARDS.map((c) => (
              <li key={c}>
                <button type="button" className="so-prob-count" onClick={() => onApply({ change: [c] })}>
                  <span className={`so-prob-ci so-prob-ci--${c.toLowerCase()}`} aria-hidden="true">{CHANGE_GLYPH[c] ?? '•'}</span>
                  {changeLabel(c)} <strong>{(overview.byChange[c] ?? 0).toLocaleString()}</strong>
                  <span className="visually-hidden">, apply filter</span>
                </button>
              </li>
            ))}
          </ul>
          <p className="so-text-muted so-small mb-0">{PROBLEM_COPY.changedCaption}</p>
        </Card>

        {overview.verifiedFixedCount !== undefined && (
          <Card className="so-prob-card">
            <CardHead icon={ShieldCheck} title="Verified fixed since last scan" />
            <button type="button" className="so-prob-count so-prob-count--big" onClick={() => onApply({ status: ['Resolved'] })}>
              {overview.verifiedFixedCount.toLocaleString()}
              <span className="visually-hidden"> verified fixed problems, show them</span>
            </button>
          </Card>
        )}

        <Card className="so-prob-card">
          <CardHead icon={Tag} title="By category" />
          <ul className="so-a11y-plainlist">
            <li>
              <button type="button" className="so-prob-count" onClick={() => onApply({ category: ['Seo'] })}>
                SEO <strong>{(overview.byCategory.Seo ?? 0).toLocaleString()}</strong>
                <span className="visually-hidden">, apply filter</span>
              </button>
            </li>
            <li>
              <button type="button" className="so-prob-count" onClick={() => onApply({ category: ['Accessibility'] })}>
                Accessibility <strong>{(overview.byCategory.Accessibility ?? 0).toLocaleString()}</strong>
                <span className="visually-hidden">, apply filter</span>
              </button>
              {needsReview > 0 && (
                <button
                  type="button"
                  className="so-prob-count so-small"
                  onClick={() => onApply({ category: ['Accessibility'], reviewType: 'NeedsReview' })}
                >
                  {needsReview.toLocaleString()} need manual review
                </button>
              )}
            </li>
          </ul>
        </Card>

        <Card className="so-prob-card">
          <CardHead icon={Globe} title="Top websites" />
          {overview.topWebsites.length === 0 ? (
            <p className="so-text-muted so-small mb-0">No websites with problems.</p>
          ) : (
            <ul className="so-a11y-plainlist">
              {overview.topWebsites.slice(0, 5).map((w) => (
                <li key={w.websiteId}>
                  <button type="button" className="so-prob-count" onClick={() => onApply({ websiteId: [w.websiteId] })}>
                    <span className="so-prob-site">{w.websiteName}</span>
                    <span className="so-prob-pills">
                      <span><span className="so-prob-pill so-prob-pill--error">{w.errors}</span> errors</span>
                      <span><span className="so-prob-pill so-prob-pill--warning">{w.warnings}</span> warnings</span>
                      <span><span className="so-prob-pill so-prob-pill--total">{w.total}</span> total</span>
                    </span>
                    <span className="visually-hidden">, apply filter</span>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </Card>
      </div>

      <p className="so-prob-scanbar">
        <CalendarClock size={16} />
        {overview.lastScanCompletedAt
          ? <>Data from scans completed up to {formatDate(overview.lastScanCompletedAt)} · Updated {relativeTime(overview.generatedAt)}</>
          : <>Updated {relativeTime(overview.generatedAt)}</>}
      </p>

      {overview.disclaimers.map((d) => <A11yDisclaimer key={d} text={d} />)}
    </>
  );
}
