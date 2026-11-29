import { useState } from 'react';
import { Button } from '../../../components/Button';
import { Dialog } from '../../../components/Dialog';
import { Alert } from '../../../components/Alert';
import { Eye, Pencil, Plus } from '../../../components/icons';
import { showToast } from '../../../components/Toast';
import { deleteKeywordMapping, listKeywordMappings } from '../../../api/keywordMappingApi';
import type { KmMapping, KmMappingListParams } from '../../../types/keywordMapping';
import { formatDateTime, pagePath } from '../lib';
import type { TabProps } from '../pageFacts/Controls';
import { safeHttpUrl } from '../pageFacts/lib';
import { Chip, MdTable, UrlCell } from '../metadata/MdTable';
import { ActionMenu, type MenuItem } from '../sitemap/ActionMenu';
import { ExportButton } from './ExportButton';
import { MappingFormDialog, type MappingDialogMode } from './MappingFormDialog';
import { MAPPING_STATUSES, INTENTS, kmErrorMessage, kmLabel, mappingFiltersFromUrl, opts } from './lib';

// FE-ON-010.2: Keyword Mapping list. Search, filters, paging and export run on the server. Editing needs a write role; everyone else gets a read-only view.

const dash = () => <span className="so-text-muted" aria-label="Not available">—</span>;

interface Props extends TabProps {
  websiteUrl: string;
  canWrite: boolean;
  /** Bumped after a change so the table reloads from the backend. */
  tableVersion: number;
  /** Called after a mapping was saved or removed, so the dashboard numbers reload too. */
  onChanged: () => void;
}

interface DialogState {
  mode: MappingDialogMode;
  row?: KmMapping;
}

export function MappingsTab({ websiteId, auditId, websiteUrl, canWrite, tableVersion, onChanged, params, update }: Props) {
  const [dialog, setDialog] = useState<DialogState | null>(null);
  const [removing, setRemoving] = useState<KmMapping | null>(null);
  const [removeBusy, setRemoveBusy] = useState(false);
  const [removeError, setRemoveError] = useState<string | null>(null);

  const confirmRemove = async () => {
    if (!removing?.id || removeBusy) return;
    setRemoveBusy(true);
    setRemoveError(null);
    try {
      await deleteKeywordMapping(websiteId, auditId, removing.id);
      showToast('Mapping removed.');
      setRemoving(null);
      onChanged();
    } catch (e) {
      setRemoveError(kmErrorMessage(e));
    } finally {
      setRemoveBusy(false);
    }
  };

  const closeRemove = () => {
    setRemoving(null);
    setRemoveError(null);
  };

  return (
    <>
      <MdTable<KmMapping, KmMappingListParams>
        name="Keyword mappings" noun="pages" scope={`${websiteId}|${auditId}|${tableVersion}`} params={params} update={update}
        searchLabel="Search keyword mappings" searchPlaceholder="Search by URL or keyword..."
        emptyTitle="No pages found" emptyText="No pages were found for this audit. Add a mapping to assign keywords to a page."
        listFilters={mappingFiltersFromUrl(params)} rowKey={(r) => r.crawlPageId}
        filters={[
          { param: 'status', label: 'Mapping', options: opts(MAPPING_STATUSES) },
          { param: 'intent', label: 'Intent', options: opts(INTENTS) },
        ]}
        load={(p, signal) => listKeywordMappings(websiteId, auditId, p, signal)}
        trailing={
          <>
            <Button type="button" variant="primary" className="so-onpage__btn so-onpage__btn--primary" disabled={!canWrite}
              title={canWrite ? undefined : 'You do not have permission to edit keyword mappings'} onClick={() => setDialog({ mode: 'add' })}>
              <Plus size={16} />Add Mapping
            </Button>
            {/* The backend has no mapping import, so the button stays disabled rather than offering a flow that cannot work. */}
            <Button type="button" className="so-onpage__btn" disabled title="CSV import is not available yet: the backend has no import endpoint">Import CSV</Button>
            <ExportButton />
          </>
        }
        columns={[
          { header: 'Page URL', cell: (r) => <UrlCell url={r.pageUrl} path={pagePath(r.pageUrl)} /> },
          { header: 'Primary Keyword', cell: (r) => r.primaryKeyword || dash() },
          {
            header: 'Secondary Keywords',
            cell: (r) => ((r.secondaryKeywords ?? []).length > 0
              ? <ul className="so-km__tags so-km__tags--cell" aria-label={`Secondary keywords of ${pagePath(r.pageUrl)}`}>{r.secondaryKeywords.map((k) => <li key={k} className="so-km__tag">{k}</li>)}</ul>
              : dash()),
          },
          { header: 'Intent', cell: (r) => <Chip value={r.intent} /> },
          { header: 'Status', cell: (r) => <Chip value={r.status} label={kmLabel(r.status)} /> },
          { header: 'Last Updated', cell: (r) => (r.updatedAt ? formatDateTime(r.updatedAt) : dash()) },
          {
            header: 'Actions',
            cell: (r) => {
              const href = safeHttpUrl(r.pageUrl);
              const items: MenuItem[] = [{ label: 'View mapping', onSelect: () => setDialog({ mode: 'view', row: r }) }];
              if (canWrite) items.push({ label: 'Edit mapping', onSelect: () => setDialog({ mode: 'edit', row: r }) });
              if (canWrite && r.id) items.push({ label: 'Remove mapping', onSelect: () => setRemoving(r) });
              if (href) items.push({ label: 'Open page', href });
              const name = pagePath(r.pageUrl);
              return (
                <span className="so-pf__actions">
                  <button type="button" className="so-pf__icon-link" aria-label={`View mapping of ${name}`} title="View mapping" onClick={() => setDialog({ mode: 'view', row: r })}><Eye size={16} /></button>
                  {canWrite && <button type="button" className="so-pf__icon-link" aria-label={`Edit mapping of ${name}`} title="Edit mapping" onClick={() => setDialog({ mode: 'edit', row: r })}><Pencil size={16} /></button>}
                  <ActionMenu label={name} items={items} />
                </span>
              );
            },
          },
        ]}
      />
      {!canWrite && <p className="so-text-muted so-small mt-2 mb-0">You can view keyword mappings but you do not have permission to change them.</p>}

      {dialog && (
        <MappingFormDialog
          key={`${dialog.mode}|${dialog.row?.crawlPageId ?? 'new'}`} mode={dialog.mode} row={dialog.row} websiteId={websiteId} auditId={auditId} websiteUrl={websiteUrl}
          onClose={() => setDialog(null)} onSaved={() => { setDialog(null); onChanged(); }}
        />
      )}

      {removing && (
        <Dialog title="Remove this keyword mapping?" onClose={removeBusy ? () => undefined : closeRemove}>
          <p>The keywords assigned to <strong>{pagePath(removing.pageUrl)}</strong> are removed from SpocOrbit. The page and its content are not changed. The removal is recorded in Mapping History.</p>
          {removeError && <Alert variant="error">{removeError}</Alert>}
          <div className="so-dialog__foot">
            <Button variant="danger" onClick={() => void confirmRemove()} disabled={removeBusy}>{removeBusy ? 'Removing…' : 'Remove mapping'}</Button>
            <Button onClick={closeRemove} disabled={removeBusy}>Cancel</Button>
          </div>
        </Dialog>
      )}
    </>
  );
}
