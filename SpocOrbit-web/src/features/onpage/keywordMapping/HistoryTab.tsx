import { useState } from 'react';
import { Dialog } from '../../../components/Dialog';
import { Button } from '../../../components/Button';
import { Eye } from '../../../components/icons';
import { listKeywordMappingHistory } from '../../../api/keywordMappingApi';
import type { KmHistoryEntry, KmHistoryListParams } from '../../../types/keywordMapping';
import { formatDateTimeLong, formatDateTime } from '../lib';
import type { TabProps } from '../pageFacts/Controls';
import { Chip, Clip, MdTable } from '../metadata/MdTable';
import { Facts, dash } from '../contentQuality/IssueDetailPanels';
import { historyFiltersFromUrl } from './lib';

// FE-ON-010.6: Mapping History (read-only, newest first, paged on the server). BE-ON-010 offers no history search or filters, so none are shown.

const keywords = (list: string[]) => (list.length > 0 ? list.join(', ') : dash(null));

function DetailsDialog({ entry, onClose }: { entry: KmHistoryEntry; onClose: () => void }) {
  return (
    <Dialog title="Mapping change details" onClose={onClose}>
      <Facts
        rows={[
          ['Page URL', entry.pageUrl],
          ['Change type', <Chip key="c" value={entry.changeType} />],
          ['Previous primary keyword', entry.previousPrimaryKeyword || dash(null)],
          ['New primary keyword', entry.newPrimaryKeyword || dash(null)],
          ['Previous secondary keywords', keywords(entry.previousSecondaryKeywords ?? [])],
          ['New secondary keywords', keywords(entry.newSecondaryKeywords ?? [])],
          ['Changed by', entry.changedBy || dash(null)],
          ['Changed at', formatDateTimeLong(entry.changedAt)],
        ]}
      />
      <div className="so-dialog__foot"><Button onClick={onClose}>Close</Button></div>
    </Dialog>
  );
}

interface Props extends TabProps {
  tableVersion: number;
}

export function HistoryTab({ websiteId, auditId, tableVersion, params, update }: Props) {
  const [viewing, setViewing] = useState<KmHistoryEntry | null>(null);
  return (
    <>
      <MdTable<KmHistoryEntry, KmHistoryListParams>
        name="Mapping history" noun="changes" scope={`${websiteId}|${auditId}|${tableVersion}`} params={params} update={update}
        searchLabel="Search mapping history" searchPlaceholder="Search by URL or keyword..." noSearch
        emptyTitle="No mapping changes yet" emptyText="Changes to keyword mappings are listed here, newest first."
        listFilters={historyFiltersFromUrl(params)} rowKey={(r) => r.id}
        filters={[]}
        load={(p, signal) => listKeywordMappingHistory(websiteId, auditId, p, signal)}
        columns={[
          { header: 'Page URL', cell: (r) => <Clip text={r.pageUrl} max={280} /> },
          { header: 'Previous Primary Keyword', cell: (r) => (r.previousPrimaryKeyword ? <span className="so-km__prev">{r.previousPrimaryKeyword}</span> : dash(null)) },
          { header: 'New Primary Keyword', cell: (r) => (r.newPrimaryKeyword ? <span className="so-km__new">{r.newPrimaryKeyword}</span> : dash(null)) },
          { header: 'Change Type', cell: (r) => <Chip value={r.changeType} /> },
          { header: 'Changed By', cell: (r) => r.changedBy || dash(null) },
          { header: 'Changed At', cell: (r) => formatDateTime(r.changedAt) },
          {
            header: 'Actions',
            cell: (r) => (
              <button type="button" className="so-pf__icon-link" aria-label={`View details of the change to ${r.pageUrl}`} title="View details" onClick={() => setViewing(r)}><Eye size={16} /></button>
            ),
          },
        ]}
      />
      {viewing && <DetailsDialog entry={viewing} onClose={() => setViewing(null)} />}
    </>
  );
}
