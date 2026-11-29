import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { listRecommendations } from '../../../api/recommendationsApi';
import type { TabProps } from '../pageFacts/Controls';
import { useRequest } from '../pageFacts/hooks';
import { VersionsView } from './VersionsView';
import { can } from './lib';

// FE-ON-011.6: Versions & History. Versions belong to one recommendation, so the page first asks which one (the 50 most recently updated for this audit).

export function VersionsTab({ websiteId, auditId, params, update, version, onChanged }: Pick<TabProps, 'websiteId' | 'params' | 'update'> & { auditId?: string; version: number; onChanged: () => void }) {
  const list = useRequest(`versions-picker|${websiteId}|${auditId ?? ''}|${version}`, (signal) => listRecommendations(websiteId, { pageNumber: 1, pageSize: 50, auditId }, signal), true);
  const items = list.data?.items ?? [];
  const selected = items.find((r) => r.id === params.get('rec'));

  if (list.loading && !list.data) return <div className="so-skeleton" role="status" aria-label="Loading recommendations" />;
  if (list.error) return <Alert variant="error">{list.error} <Button type="button" onClick={() => list.reload()}>Retry</Button></Alert>;
  if (items.length === 0) return <div className="so-empty"><div className="so-empty__title">No recommendations yet</div><div className="so-text-muted">Version history appears once a recommendation exists.</div></div>;

  return (
    <>
      <label className="so-pf__filter">
        <span>Recommendation:</span>
        <select value={selected?.id ?? ''} onChange={(e) => update({ rec: e.target.value || undefined })}>
          <option value="">Select a recommendation…</option>
          {items.map((r) => <option key={r.id} value={r.id}>{r.title}</option>)}
        </select>
      </label>
      {!selected && <p className="so-text-muted mt-2">Select a recommendation to see its versions and activity.</p>}
      {selected && <VersionsView key={selected.id} websiteId={websiteId} recommendationId={selected.id} allowRestore={can(selected, 'restore')} showActivity version={version} onRestored={onChanged} />}
    </>
  );
}
