import type { ReactNode } from 'react';
import type {
  OprContentData, OprIssueRow, OprLinksData, OprMetadataData, OprPerformanceData, OprSection, OprSitemapData, OprTechnicalIssueRow,
} from '../../../types/onPageReport';
import { formatDateTime, formatNumber, humanizeRuleCode } from '../lib';
import { Chip, Clip } from '../metadata/MdTable';
import { msText, orNa } from './lib';
import { PerformanceTrendChart } from './ReportVisuals';

// FE-ON-014-F1.6: the report sections arrive whole in the preview (the backend does not page or filter them; severity / category are chosen when the report is
// created, and a section is cut at the backend's row cap and marked Partial). Rows are therefore rendered as given, with "Showing N of M" when cut.

const num = (v: number | null | undefined) => orNa(v, formatNumber);

interface Col<T> { header: string; cell: (r: T) => ReactNode }

function Rows<T>({ label, rows, columns, empty, rowKey }: { label: string; rows: T[]; columns: Array<Col<T>>; empty: string; rowKey: (r: T, i: number) => string }) {
  if (rows.length === 0) return <p className="so-text-muted mb-0">{empty}</p>;
  return (
    <div className="so-table-scroll">
      <table className="so-table so-pf__table" aria-label={label}>
        <thead><tr>{columns.map((c) => <th key={c.header} scope="col">{c.header}</th>)}</tr></thead>
        <tbody>{rows.map((r, i) => <tr key={rowKey(r, i)}>{columns.map((c) => <td key={c.header}>{c.cell(r)}</td>)}</tr>)}</tbody>
      </table>
    </div>
  );
}

const Block = ({ title, children }: { title: string; children: ReactNode }) => (
  <section className="mb-4"><h4 className="so-card__title so-small">{title}</h4>{children}</section>
);

const ISSUES: Array<Col<OprIssueRow>> = [
  { header: 'Issue', cell: (r) => <><strong>{r.title}</strong><div className="so-text-muted so-small">{r.ruleCode}</div></> },
  { header: 'Category', cell: (r) => r.category },
  { header: 'Severity', cell: (r) => <Chip value={r.severity} /> },
  { header: 'Affected pages', cell: (r) => formatNumber(r.affectedPages) },
  { header: 'Evidence', cell: (r) => <Clip text={r.evidence} /> },
  { header: 'Recommendation', cell: (r) => <Clip text={r.recommendation} /> },
];
const issuesBlock = (rows: OprIssueRow[]) => (
  <Block title="Findings"><Rows label="Findings" rows={rows} columns={ISSUES} empty="No findings were reported for this section." rowKey={(r, i) => `${r.ruleCode}|${i}`} /></Block>
);
const Facts = ({ items }: { items: Array<[string, ReactNode]> }) => (
  <dl className="so-am__facts so-am__facts--compact mb-3">{items.map(([k, v]) => <div key={k}><dt>{k}</dt><dd>{v}</dd></div>)}</dl>
);

function TechnicalIssues({ rows }: { rows: OprTechnicalIssueRow[] }) {
  return (
    <Rows label="Technical issues" rows={rows} empty="No technical issues were reported for this audit." rowKey={(r) => r.issueId} columns={[
      { header: 'Issue', cell: (r) => <><strong>{humanizeRuleCode(r.title)}</strong><div className="so-text-muted so-small">{r.ruleCode}</div></> },
      { header: 'Category', cell: (r) => orNa(r.category) },
      { header: 'Severity', cell: (r) => <Chip value={r.severity} /> },
      { header: 'Affected page', cell: (r) => <Clip text={r.affectedPage} /> },
      { header: 'Evidence', cell: (r) => <Clip text={r.evidence} /> },
      { header: 'Recommended action', cell: (r) => <Clip text={r.recommendedAction} /> },
      { header: 'Status', cell: (r) => r.status },
    ]} />
  );
}

function Metadata({ d }: { d: OprMetadataData }) {
  return (
    <>
      <Facts items={[['Pages analyzed', formatNumber(d.pagesAnalyzed)], ['With title', formatNumber(d.pagesWithTitle)], ['With meta description', formatNumber(d.pagesWithMetaDescription)], ['With H1', formatNumber(d.pagesWithH1)], ['Findings', formatNumber(d.totalIssues)]]} />
      <Block title="Pages">
        <Rows label="Metadata pages" rows={d.pages} empty="No pages were reported." rowKey={(r) => r.pageUrl} columns={[
          { header: 'Page', cell: (r) => <Clip text={r.pageUrl} /> }, { header: 'Title', cell: (r) => <Clip text={r.title} /> }, { header: 'Canonical', cell: (r) => <Clip text={r.canonicalUrl} /> },
          { header: 'Indexability', cell: (r) => r.indexability }, { header: 'Issues', cell: (r) => formatNumber(r.issueCount) },
        ]} />
      </Block>
      {issuesBlock(d.issues)}
    </>
  );
}

function Content({ d }: { d: OprContentData }) {
  return (
    <>
      <Facts items={[['Pages analyzed', formatNumber(d.pagesAnalyzed)], ['Thin content pages', formatNumber(d.thinContentPages)], ['Content quality score', orNa(d.contentQualityScore)]]} />
      <Block title="Pages">
        <Rows label="Content pages" rows={d.pages} empty="No pages were reported." rowKey={(r) => r.pageUrl} columns={[
          { header: 'Page', cell: (r) => <Clip text={r.pageUrl} /> }, { header: 'Word count', cell: (r) => num(r.wordCount) }, { header: 'Quality score', cell: (r) => orNa(r.qualityScore) },
          { header: 'Page type', cell: (r) => r.pageType }, { header: 'Issues', cell: (r) => formatNumber(r.issueCount) },
        ]} />
      </Block>
      {issuesBlock(d.issues)}
    </>
  );
}

function Links({ d }: { d: OprLinksData }) {
  return (
    <>
      <Facts items={[['Internal links', formatNumber(d.internalLinks)], ['External links', formatNumber(d.externalLinks)], ['Broken internal', formatNumber(d.brokenInternalLinks)], ['Redirecting internal', formatNumber(d.redirectingInternalLinks)], ['Orphan-page candidates', formatNumber(d.orphanPageCandidates)]]} />
      <Block title="Links">
        <Rows label="Links" rows={d.links} empty="No links were reported." rowKey={(r, i) => `${r.sourceUrl}|${r.targetUrl}|${i}`} columns={[
          { header: 'Source', cell: (r) => <Clip text={r.sourceUrl} /> }, { header: 'Destination', cell: (r) => <Clip text={r.targetUrl} /> }, { header: 'Type', cell: (r) => r.linkType },
          { header: 'HTTP status', cell: (r) => num(r.httpStatusCode) }, { header: 'State', cell: (r) => (r.isBroken ? 'Broken' : r.isRedirect ? 'Redirect' : r.isBroken === null ? 'Unavailable' : 'OK') },
        ]} />
      </Block>
      {issuesBlock(d.issues)}
    </>
  );
}

function Sitemap({ d }: { d: OprSitemapData }) {
  return (
    <>
      <Facts items={[['Discovery', d.discoveryStatus], ['Sitemaps', formatNumber(d.sitemapCount)], ['URLs', formatNumber(d.totalUrls)], ['URLs with errors', formatNumber(d.errorUrls)], ['Crawl vs sitemap', d.comparisonState], ['Crawled, not in sitemap', num(d.crawlOnlyUrls)], ['In sitemap, not crawled', num(d.sitemapOnlyUrls)]]} />
      <Block title="Sitemaps">
        <Rows label="Sitemaps" rows={d.sitemaps} empty="No sitemap was discovered." rowKey={(r) => r.sitemapUrl} columns={[
          { header: 'Sitemap', cell: (r) => <Clip text={r.sitemapUrl} /> }, { header: 'Type', cell: (r) => r.sitemapType }, { header: 'URLs', cell: (r) => formatNumber(r.urlCount) }, { header: 'Validation', cell: (r) => r.validationStatus },
        ]} />
      </Block>
      {issuesBlock(d.issues)}
    </>
  );
}

function Performance({ d }: { d: OprPerformanceData }) {
  return (
    <>
      <Facts items={[['Provider', orNa(d.provider)], ['Not measured', d.unavailableMetrics.length ? d.unavailableMetrics.join(', ') : 'None']]} />
      {/* Design gap 4: the design's Performance Trends chart, from the trend the server includes. */}
      {d.trend && d.trend.length > 0 && <Block title="Performance trend"><PerformanceTrendChart trend={d.trend} /></Block>}
      <Rows label="Performance measurements" rows={d.pages} empty="No performance measurements were reported." rowKey={(r, i) => `${r.pageUrl}|${r.device}|${r.measurementType}|${i}`} columns={[
        { header: 'Page', cell: (r) => <Clip text={r.pageUrl} /> }, { header: 'Device', cell: (r) => r.device }, { header: 'Source', cell: (r) => r.source }, { header: 'Lab / Field', cell: (r) => r.measurementType },
        { header: 'Measured', cell: (r) => formatDateTime(r.measuredAt) }, { header: 'Score', cell: (r) => num(r.score) }, { header: 'LCP', cell: (r) => msText(r.lcp) },
        { header: 'INP', cell: (r) => msText(r.inp) }, { header: 'CLS', cell: (r) => orNa(r.cls) },
      ]} />
    </>
  );
}

/** One non-summary section of the preview. An Unavailable section has no data (the caller shows its reason instead). */
export function ReportSectionTable({ section }: { section: OprSection }) {
  if (section.data == null) return null;
  const cut = section.totalRows > section.rowCount ? <p className="so-text-muted so-small" role="status">Showing {formatNumber(section.rowCount)} of {formatNumber(section.totalRows)} rows. The report is cut at the server's row limit.</p> : null;
  let body: ReactNode = null;
  switch (section.key) {
    case 'technicalIssues': body = <TechnicalIssues rows={section.data as OprTechnicalIssueRow[]} />; break;
    case 'metadata': body = <Metadata d={section.data as OprMetadataData} />; break;
    case 'content': body = <Content d={section.data as OprContentData} />; break;
    case 'links': body = <Links d={section.data as OprLinksData} />; break;
    case 'sitemap': body = <Sitemap d={section.data as OprSitemapData} />; break;
    case 'performance': body = <Performance d={section.data as OprPerformanceData} />; break;
    default: break;
  }
  return <div>{cut}{body}</div>;
}
