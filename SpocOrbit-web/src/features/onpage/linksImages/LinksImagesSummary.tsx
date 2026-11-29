import { Card } from '../../../components/Card';
import { ArrowDown, ArrowUp, CircleCheck, ExternalLink, GitCompare, Image, Info, Lightbulb, Link2, Network, TriangleAlert, type IconComponent } from '../../../components/icons';
import type { LiBucket, LiKpiKey, LiSummary } from '../../../types/linksImages';
import { formatNumber } from '../lib';
import { CrawlCard } from '../components/CrawlCard';

// DG-ON-007: KPI cards, the three analytics panels and Key Insights. Every number and sentence is the backend's; nothing is summed or derived here.

interface StatItem {
  /** The summary field shown on the card (also its key in `summary.changes`). */
  key: LiKpiKey;
  label: string;
  /** Shown as a tooltip. */
  hint?: string;
  /** The change is good when it goes up (links, images) or when it goes down (broken, redirecting, orphan, issues). */
  upIsGood: boolean;
  icon: IconComponent;
  tone: 'blue' | 'red' | 'amber';
}

/**
 * GAP-11: % change versus the previous audit, as sent by the backend (`summary.changes`); nothing is derived here. Nothing is shown when the
 * backend sent no figure (no earlier analyzed audit, or its value was zero).
 */
function Trend({ pct, upIsGood }: { pct: number | null; upIsGood: boolean }) {
  if (pct == null) return null;
  const flat = pct === 0;
  const Arrow = pct > 0 ? ArrowUp : ArrowDown;
  return (
    <span className="so-md__card-pill">
      <span className={`so-crawl__delta so-crawl__delta--${flat ? 'flat' : pct > 0 === upIsGood ? 'good' : 'bad'}`}>
        {!flat && <Arrow size={12} strokeWidth={3} />}
        {pct > 0 ? '+' : ''}{pct}%
        <span className="visually-hidden"> compared with the previous audit</span>
      </span>
    </span>
  );
}

export function LinksImagesStatCards({ summary }: { summary: LiSummary }) {
  const cards: StatItem[] = [
    { key: 'totalInternalLinks', label: 'Internal Links', upIsGood: true, icon: Link2, tone: 'blue' },
    { key: 'outgoingLinks', label: 'Outgoing Links', upIsGood: true, icon: ExternalLink, tone: 'blue' },
    { key: 'brokenInternalLinks', label: 'Broken Internal Links', upIsGood: false, icon: Link2, tone: 'red' },
    { key: 'redirectingInternalLinks', label: 'Redirecting Links', upIsGood: false, icon: GitCompare, tone: 'blue' },
    { key: 'orphanPageCandidates', label: 'Orphan Page Candidates', hint: 'Candidates, not confirmed orphans: pages that were not crawled may still link to them.', upIsGood: false, icon: Network, tone: 'amber' },
    { key: 'imagesAnalyzed', label: 'Images Analyzed', upIsGood: true, icon: Image, tone: 'blue' },
    { key: 'imageIssues', label: 'Image Issues', upIsGood: false, icon: Image, tone: 'amber' },
  ];
  return (
    <ul className="so-md__metrics so-li__metrics" aria-label="Links and images statistics">
      {cards.map((c) => (
        <li key={c.label} className="so-md__card" title={c.hint}>
          <span className={`so-md__card-icon so-md__card-icon--${c.tone}`} aria-hidden="true"><c.icon size={22} /></span>
          <div className="so-md__card-body">
            <span className="so-md__card-value">{formatNumber(summary[c.key] ?? 0)}</span>
            <span className="so-md__card-label">{c.label}</span>
            <Trend pct={summary.changes?.[c.key] ?? null} upIsGood={c.upIsGood} />
          </div>
        </li>
      ))}
    </ul>
  );
}

const R = 15.9155; // circumference = 100, so a segment's length equals its percentage
const INSIGHT_ICON = { success: CircleCheck, warning: TriangleAlert, info: Info } as const;
const INSIGHT_PREFIX = { success: 'Good: ', warning: 'Warning: ', info: 'Note: ' } as const;

/** Horizontal bars. The bar length is only a visual ratio to the largest bucket; the count is the backend's. */
const RULE_KEY = /^(LINK|IMG)-\d{3}$/i;

/** A bar whose key is a rule code opens the matching issues (`onRule`); any other bar is only a figure. */
function Bars({ buckets, label, emptyTitle, onRule }: { buckets: LiBucket[]; label: string; emptyTitle: string; onRule: (ruleCode: string) => void }) {
  const max = Math.max(...buckets.map((b) => b.count), 0);
  if (buckets.length === 0) return <div className="so-empty"><div className="so-empty__title">{emptyTitle}</div></div>;
  return (
    <ul className="so-tech__bars" aria-label={label}>
      {buckets.map((b, i) => {
        const row = (
          <>
            <span className="so-tech__bar-label">{b.label}</span>
            <span className="so-tech__bar-track" aria-hidden="true">
              <span className={`so-tech__bar-fill so-md-bar--${i % 6}`} style={{ width: `${max > 0 ? Math.max(2, Math.round((b.count / max) * 100)) : 0}%` }} />
            </span>
            <span className="so-tech__bar-count">{formatNumber(b.count)}</span>
          </>
        );
        return RULE_KEY.test(b.key) ? (
          <li key={b.key}>
            <button type="button" className="so-tech__bar-btn" onClick={() => onRule(b.key.toUpperCase())} aria-label={`Show ${b.label} issues, ${formatNumber(b.count)}`} title="Show these issues in the table below">{row}</button>
          </li>
        ) : <li key={b.key} className="so-tech__bar-btn so-li__bar">{row}</li>;
      })}
    </ul>
  );
}

/** `onRule` opens the Link Issues or Image Issues tab filtered to that rule. */
export function LinksImagesAnalytics({ summary, onRule }: { summary: LiSummary; onRule: (tab: 'link-issues' | 'image-issues', ruleCode: string) => void }) {
  const dist = summary.internalLinkDistribution;
  // Donut geometry only: a segment's length is the bucket's share of the listed buckets. The counts shown are the backend's.
  const listed = dist.reduce((n, b) => n + b.count, 0);
  const pct = (b: LiBucket) => (listed > 0 ? (b.count / listed) * 100 : 0);
  const share = (b: LiBucket) => `${Math.round(pct(b) * 10) / 10}%`;
  let offset = 0;
  return (
    <>
      <div className="so-crawl__row so-crawl__row--three so-tech__analytics">
        <CrawlCard title="Link Issues by Type" loading={false} error={null}>
          <Bars buckets={summary.linkIssueDistribution} label="Link issues by type" emptyTitle="No link issues found" onRule={(r) => onRule('link-issues', r)} />
        </CrawlCard>

        <CrawlCard title="Internal Link Distribution" loading={false} error={null}>
          {dist.length === 0 ? (
            <div className="so-empty"><div className="so-empty__title">No internal link data</div></div>
          ) : (
            <div className="so-tech__donut-row">
              <svg viewBox="0 0 42 42" className="so-tech__donut" role="img" aria-label={`Internal link distribution: ${dist.map((b) => `${b.label} ${formatNumber(b.count)}`).join(', ')}.`}>
                <circle cx="21" cy="21" r={R} className="so-tech__donut-bg" />
                {dist.map((b, i) => {
                  const len = Math.max(0, Math.min(100, pct(b)));
                  const seg = b.count > 0 && <circle key={b.key} cx="21" cy="21" r={R} className={`so-tech__seg so-li-seg--${i % 3}`} strokeDasharray={`${len} ${100 - len}`} strokeDashoffset={25 - offset} />;
                  offset += len;
                  return seg;
                })}
                <text x="21" y="21" textAnchor="middle" className="so-tech__donut-total">{formatNumber(summary.totalInternalLinks)}</text>
                <text x="21" y="26" textAnchor="middle" className="so-tech__donut-sub">Internal Links</text>
              </svg>
              <ul className="so-tech__legend" aria-label="Internal link distribution breakdown">
                {dist.map((b, i) => (
                  <li key={b.key}>
                    <span className={`so-tech__dot so-li-dot--${i % 3}`} aria-hidden="true" />
                    <span>{b.label}</span>
                    <span className="so-tech__legend-value">{formatNumber(b.count)} ({share(b)})</span>
                  </li>
                ))}
              </ul>
            </div>
          )}
        </CrawlCard>

        <CrawlCard title="Image Issues by Type" loading={false} error={null}>
          <Bars buckets={summary.imageIssueDistribution} label="Image issues by type" emptyTitle="No image issues found" onRule={(r) => onRule('image-issues', r)} />
        </CrawlCard>
      </div>

      <Card className="so-li__insights-card">
        <div className="so-li__insights">
          <h3 className="so-li__insights-title"><Lightbulb size={20} /> Key Insights</h3>
          {summary.keyInsights.length === 0 ? (
            <p className="so-text-muted mb-0">No insights are available for this audit.</p>
          ) : (
            <ul className="so-li__insights-list" aria-label="Key insights">
              {summary.keyInsights.map((s) => {
                const Icon = INSIGHT_ICON[s.tone];
                return (
                  <li key={s.text} className={`so-li__insight so-li__insight--${s.tone}`}>
                    <Icon size={28} />
                    <span className="visually-hidden">{INSIGHT_PREFIX[s.tone]}</span>
                    <span>{s.text}</span>
                  </li>
                );
              })}
            </ul>
          )}
        </div>
      </Card>
    </>
  );
}
