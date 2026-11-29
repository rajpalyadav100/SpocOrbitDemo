import type { ReactNode } from 'react';
import type { ExtractionSummary, PageFactsOverview } from '../../../types/pageFacts';
import { formatNumber, percentOf } from '../lib';
import { CrawlCard } from '../components/CrawlCard';
import { CrawlStatCards, type CrawlStat } from '../components/CrawlStatCards';
import { FileText, Globe, Info, Layers, Link2, ListChecks, Network, Ruler, type IconComponent } from '../../../components/icons';
import { countWithPercent, percentText } from './lib';

// DG-ON-003: summary cards, extraction coverage, overview and other-elements cards. Every value comes from the API.
// The backend sends no trend field, so the change pill compares with the extraction summary of the previous audit
// (also from the API). It shows only when that audit has extraction data to compare with.

const cardValues = (s: ExtractionSummary) => [s.totalPages - s.pendingPages, s.htmlPages, s.totalImages, s.totalLinks, s.structuredDataPages];

export function ExtractionStatCards({ summary, previous, loading }: { summary: ExtractionSummary | null; previous?: ExtractionSummary | null; loading: boolean }) {
  const cur = summary ? cardValues(summary) : null;
  const prev = previous && previous.status !== 'NotStarted' ? cardValues(previous) : null;
  const delta = (i: number): CrawlStat['delta'] =>
    cur && prev && prev[i] > 0 ? { percent: ((cur[i] - prev[i]) / prev[i]) * 100, upIsGood: true } : null;
  const stats: CrawlStat[] = [
    { label: 'Pages Extracted', description: 'Pages processed by extraction', value: cur ? cur[0] : null, delta: delta(0) },
    { label: 'HTML Pages', description: 'Pages containing supported HTML', value: cur ? cur[1] : null, delta: delta(1) },
    { label: 'Images', description: 'Total extracted images', value: cur ? cur[2] : null, delta: delta(2) },
    { label: 'Links', description: 'Total extracted links', value: cur ? cur[3] : null, delta: delta(3) },
    { label: 'Structured Data', description: 'Pages containing structured data', value: cur ? cur[4] : null, delta: delta(4) },
  ];
  return <CrawlStatCards stats={stats} loading={loading} />;
}

const R = 15.9155; // circumference = 100, so a segment's length equals its percentage
const GAP = 0.6;

export function ExtractionCoverage({ summary, loading, error }: { summary: ExtractionSummary | null; loading: boolean; error: string | null }) {
  const total = summary?.totalPages ?? 0;
  // Partial = extracted but missing a title, description or H1 (not a failure). Skipped/Pending show only when present.
  const rows = summary
    ? [
        { key: 'successful', label: 'Successful', note: '', count: summary.extractedPages },
        { key: 'partial', label: 'Partial', note: ' (missing some)', count: summary.partialPages },
        { key: 'failed', label: 'Failed', note: '', count: summary.failedPages },
        { key: 'other', label: 'Skipped', note: '', count: summary.skippedPages },
        { key: 'queued', label: 'Pending', note: '', count: summary.pendingPages },
      ].filter((r) => r.key === 'successful' || r.key === 'partial' || r.key === 'failed' || r.count > 0)
    : [];
  let offset = 0;
  return (
    <CrawlCard title="Extraction Coverage" loading={loading} error={error}>
      {!summary || total === 0 ? (
        <div className="so-empty"><div className="so-empty__title">No coverage yet</div><div className="so-text-muted">Coverage appears once pages are extracted.</div></div>
      ) : (
        <div className="so-onpage__donut-wrap">
          <div className="so-onpage__donut">
            <svg viewBox="0 0 42 42" role="img" aria-label={`Extraction coverage: ${rows.map((r) => `${formatNumber(r.count)} ${r.label} (${percentOf(r.count, total)})`).join(', ')}; ${formatNumber(total)} pages in total`}>
              <circle className="so-onpage__ring" cx="21" cy="21" r={R} />
              {rows.map((r) => {
                const len = (r.count / total) * 100;
                const shown = len > 0 ? Math.max(len - (len < 100 ? GAP : 0), 0.01) : 0;
                const el = (
                  <circle key={r.key} className={`so-onpage__seg so-crawl__seg--${r.key}`} cx="21" cy="21" r={R}
                    strokeDasharray={`${shown} ${100 - shown}`} strokeDashoffset={25 - offset} />
                );
                offset += len;
                return el;
              })}
            </svg>
            <div className="so-onpage__donut-total" aria-hidden="true"><strong>{formatNumber(total)}</strong><span>Pages</span></div>
          </div>
          <ul className="so-crawl__legend" aria-label="Extraction coverage summary">
            {rows.map((r) => (
              <li key={r.key}>
                <span className="so-onpage__legend-label"><span className={`so-crawl__dot so-crawl__dot--${r.key}`} aria-hidden="true" /><span className="so-pf__legend-text">{r.label}{r.note && <small className="so-text-muted">{r.note.trim()}</small>}</span></span>
                <span className="so-pf__legend-value">{formatNumber(r.count)} ({percentOf(r.count, total)})</span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </CrawlCard>
  );
}

/** A value the backend did not send reads as unavailable, never as 0. */
function Value({ children }: { children: ReactNode | null }) {
  return children === null ? <><span aria-hidden="true">—</span><span className="visually-hidden">Not available</span></> : <>{children}</>;
}

/** Headings has no icon in the icon set; the design shows a bold "H". */
const HeadingGlyph: IconComponent = () => <span className="so-pf__glyph" aria-hidden="true">H</span>;

type Row = [label: string, value: ReactNode | null, icon: IconComponent];

function Rows({ rows }: { rows: Row[] }) {
  return (
    <dl className="so-crawl__dl so-pf__facts">
      {rows.map(([label, value, Icon]) => (
        <div key={label}>
          <dt><span className="so-pf__row-icon"><Icon size={16} /></span>{label}</dt>
          <dd><Value>{value}</Value></dd>
        </div>
      ))}
    </dl>
  );
}

/** "en (2,286), hi (42), other (20)": the two biggest languages, the rest grouped as "other". Null when nothing was sent. */
function languageText(languages: PageFactsOverview['languages'] | null | undefined): string | null {
  const pairs = Object.entries(languages ?? {}).filter((e): e is [string, number] => typeof e[1] === 'number').sort((a, b) => b[1] - a[1]);
  if (pairs.length === 0) return null;
  const top = pairs.slice(0, 2).map(([code, n]) => `${code} (${formatNumber(n)})`);
  const rest = pairs.slice(2).reduce((sum, [, n]) => sum + n, 0);
  return (rest > 0 ? [...top, `other (${formatNumber(rest)})`] : top).join(', ');
}

export function PageFactsOverviewCard({ overview, loading, error }: { overview: PageFactsOverview | null; loading: boolean; error: string | null }) {
  return (
    <CrawlCard title="Page Facts Overview" subtitle="Extracted from HTML" loading={loading} error={error}>
      {overview && (
        <Rows rows={[
          ['Titles', countWithPercent(overview.titles), FileText],
          ['Meta Descriptions', countWithPercent(overview.metaDescriptions), ListChecks],
          ['Canonical URLs', countWithPercent(overview.canonicalUrls), Link2],
          ['Robots (Meta / X-Robots-Tag)', countWithPercent(overview.robotsDirectives), Info],
          ['Headings (H1–H6)', countWithPercent(overview.headings), HeadingGlyph],
        ]} />
      )}
    </CrawlCard>
  );
}

export function OtherElementsCard({ overview, loading, error }: { overview: PageFactsOverview | null; loading: boolean; error: string | null }) {
  const h = overview?.hreflang;
  return (
    <CrawlCard title="Other Extracted Elements" loading={loading} error={error}>
      {overview && (
        <Rows rows={[
          ['Language (lang)', languageText(overview.languages), Globe],
          ['Viewport', countWithPercent(overview.viewports), Ruler],
          ['Structured Data (JSON-LD)', countWithPercent(overview.structuredData), Network],
          ['Open Graph (OG)', countWithPercent(overview.openGraph), Layers],
          ['Hreflang Links', h ? `${formatNumber(h.count)} pages (${percentText(h.percentage)})` : null, Link2],
        ]} />
      )}
    </CrawlCard>
  );
}
