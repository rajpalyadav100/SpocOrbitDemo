import { Link } from 'react-router-dom';
import { Eye } from '../../../components/icons';
import { listKeywordCandidates } from '../../../api/keywordMappingApi';
import type { KmCandidate, KmCandidateListParams } from '../../../types/keywordMapping';
import type { TabProps } from '../pageFacts/Controls';
import { Chip, MdTable } from '../metadata/MdTable';
import { ActionMenu, type MenuItem } from '../sitemap/ActionMenu';
import { ExportButton } from './ExportButton';
import { CANDIDATE_STATUSES, IMPACTS, INTENTS, SIMILARITY_RANGES, candidateDetailPath, candidateFiltersFromUrl, fixTaskPath, kmLabel, opts, percentText } from './lib';

// FE-ON-010.4: potential keyword cannibalization candidates. Similarity, impact and status are the backend's. A candidate is a potential issue to review,
// never a confirmed ranking penalty.

interface Props extends TabProps {
  canWrite: boolean;
  tableVersion: number;
}

export function CandidatesTab({ websiteId, auditId, canWrite, tableVersion, params, update }: Props) {
  // Back from a detail page returns to this exact tab, filters and page.
  const from = params.toString();
  const detail = (id: string) => candidateDetailPath(id, websiteId, auditId, from);
  return (
    <>
      <p className="so-text-muted so-small">These pages may compete for the same keyword. Candidates are potential issues to review, not a confirmed diagnosis or ranking penalty.</p>
      <MdTable<KmCandidate, KmCandidateListParams>
        name="Cannibalization candidates" noun="candidates" scope={`${websiteId}|${auditId}|${tableVersion}`} params={params} update={update}
        searchLabel="Search cannibalization candidates" searchPlaceholder="Search by keyword or URL..."
        emptyTitle="No cannibalization candidates found" emptyText="No pages were found competing for the same keyword in this audit."
        listFilters={candidateFiltersFromUrl(params)} rowKey={(r) => r.id}
        filters={[
          { param: 'intent', label: 'Intent', options: opts(INTENTS) },
          { param: 'similarity', label: 'Similarity', options: SIMILARITY_RANGES.map((r) => ({ value: r.value, label: r.label })) },
          { param: 'status', label: 'Status', options: opts(CANDIDATE_STATUSES) },
          { param: 'impact', label: 'Impact', options: opts(IMPACTS) },
        ]}
        load={(p, signal) => listKeywordCandidates(websiteId, auditId, p, signal)}
        trailing={<ExportButton />}
        columns={[
          { header: 'Keyword', cell: (r) => <Link to={detail(r.id)}>{r.keyword}</Link> },
          { header: 'Competing Pages', cell: (r) => <Link to={detail(r.id)} aria-label={`${r.competingPages} competing pages for ${r.keyword}`}>{r.competingPages} {r.competingPages === 1 ? 'page' : 'pages'}</Link> },
          { header: 'Intent', cell: (r) => <Chip value={r.intent} /> },
          { header: 'Similarity', cell: (r) => percentText(r.similarity) },
          { header: 'Impact', cell: (r) => <Chip value={r.impact} /> },
          { header: 'Status', cell: (r) => <Chip value={r.status} label={kmLabel(r.status)} /> },
          {
            header: 'Actions',
            cell: (r) => {
              const items: MenuItem[] = [{ label: 'View details', to: detail(r.id) }];
              if (canWrite) items.push({ label: 'Create Fix Task', to: fixTaskPath(websiteId, auditId) });
              return (
                <span className="so-pf__actions">
                  <Link to={detail(r.id)} className="so-pf__icon-link" aria-label={`View cannibalization candidate ${r.keyword}`} title="View details"><Eye size={16} /></Link>
                  <ActionMenu label={r.keyword} items={items} />
                </span>
              );
            },
          },
        ]}
      />
    </>
  );
}
