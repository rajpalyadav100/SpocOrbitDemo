import { useState } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Dialog } from '../../../components/Dialog';
import { Eye } from '../../../components/icons';
import { newIdempotencyKey } from '../../../api/verificationApi';
import {
  compareRecommendationVersions, getRecommendationVersion, listRecommendationActivity, listRecommendationVersions, restoreRecommendationVersion,
} from '../../../api/recommendationsApi';
import type { RecVersion, RecVersionCompare } from '../../../types/recommendations';
import { formatDateTime } from '../lib';
import { Chip } from '../metadata/MdTable';
import { useRequest } from '../pageFacts/hooks';
import { ConfirmDialog } from './ConfirmDialog';
import { recErrorMessage, recLabel } from './lib';
import { useRecAction } from './useRecAction';

// FE-ON-011.6: version table, compare and restore for one recommendation (also used on the detail page and in the form's Versions tab).
// Restoring asks the backend to create a NEW version from the chosen one; history is never rewritten here.

interface Props {
  websiteId: string;
  recommendationId: string;
  /** Show the Restore action (the server still marks which versions are eligible). */
  allowRestore: boolean;
  showActivity?: boolean;
  /** Bumped by the parent after a change elsewhere. */
  version?: number;
  onRestored?: () => void;
}

const dash = <span className="so-text-muted" aria-label="Not available">—</span>;

export function VersionsView({ websiteId, recommendationId, allowRestore, showActivity, version = 0, onRestored }: Props) {
  const [reload, setReload] = useState(0);
  const versions = useRequest(`versions|${websiteId}|${recommendationId}|${version}|${reload}`, (signal) => listRecommendationVersions(websiteId, recommendationId, signal));
  const activity = useRequest(showActivity ? `activity|${websiteId}|${recommendationId}|${version}|${reload}` : null, (signal) => listRecommendationActivity(websiteId, recommendationId, signal));

  const [viewing, setViewing] = useState<RecVersion | null>(null);
  const [restoring, setRestoring] = useState<RecVersion | null>(null);
  const [fromId, setFromId] = useState('');
  const [toId, setToId] = useState('');
  const [diff, setDiff] = useState<RecVersionCompare | null>(null);
  const [diffBusy, setDiffBusy] = useState(false);
  const [diffError, setDiffError] = useState<string | null>(null);
  // One key per restore dialog: a retried click repeats the same request instead of restoring twice.
  const [restoreKey, setRestoreKey] = useState(() => newIdempotencyKey());
  const action = useRecAction(() => {
    setReload((n) => n + 1);
    onRestored?.();
  });

  const rows = versions.data ?? [];

  const compare = async () => {
    if (!fromId || !toId || diffBusy) return;
    setDiffBusy(true);
    setDiffError(null);
    try {
      setDiff(await compareRecommendationVersions(websiteId, recommendationId, fromId, toId));
    } catch (e) {
      setDiff(null);
      setDiffError(recErrorMessage(e));
    } finally {
      setDiffBusy(false);
    }
  };

  const confirmRestore = async () => {
    if (!restoring) return;
    if (await action.run(() => restoreRecommendationVersion(websiteId, recommendationId, restoring.id, restoreKey), 'Version restored as a new version.')) {
      setRestoring(null);
      setRestoreKey(newIdempotencyKey());
    }
  };

  if (versions.loading && !versions.data) return <div className="so-skeleton" role="status" aria-label="Loading versions" />;
  if (versions.error) return <Alert variant="error">{versions.error} <Button type="button" onClick={() => versions.reload()}>Retry</Button></Alert>;
  if (rows.length === 0) {
    return <div className="so-empty"><div className="so-empty__title">No version history</div><div className="so-text-muted">Versions appear after the recommendation is saved.</div></div>;
  }

  return (
    <div className="so-rec__versions">
      <div className="so-table-scroll">
        <table className="so-table" aria-label="Recommendation versions">
          <thead>
            <tr>
              <th scope="col">Version</th><th scope="col">Title / content</th><th scope="col">Changed by</th><th scope="col">Updated</th>
              <th scope="col">Source</th><th scope="col">Status</th><th scope="col"><span className="visually-hidden">Actions</span></th>
            </tr>
          </thead>
          <tbody>
            {rows.map((v) => (
              <tr key={v.id}>
                <th scope="row">v{v.versionNumber}{v.isCurrent && <span className="so-rec__current"> (Current)</span>}</th>
                <td>{v.summary ?? v.preview ?? dash}</td>
                <td>{v.changedBy ?? dash}</td>
                <td>{formatDateTime(v.changedAt)}</td>
                <td>{recLabel(v.source)}</td>
                <td><Chip value={v.status} label={recLabel(v.status)} /></td>
                <td>
                  <span className="so-pf__actions">
                    <button type="button" className="so-pf__icon-link" aria-label={`View version ${v.versionNumber}`} title="View" onClick={() => setViewing(v)}><Eye size={16} /></button>
                    {allowRestore && v.canRestore && !v.isCurrent && (
                      <Button type="button" onClick={() => { action.clearError(); setRestoring(v); }}>Restore</Button>
                    )}
                  </span>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <section className="so-rec__compare" aria-label="Compare versions">
        <h4 className="so-card__title">Compare versions</h4>
        <div className="so-pf__controls">
          <label className="so-pf__filter">
            <span>From:</span>
            <select value={fromId} onChange={(e) => setFromId(e.target.value)}>
              <option value="">Select…</option>
              {rows.map((v) => <option key={v.id} value={v.id}>v{v.versionNumber}{v.isCurrent ? ' (Current)' : ''}</option>)}
            </select>
          </label>
          <label className="so-pf__filter">
            <span>To:</span>
            <select value={toId} onChange={(e) => setToId(e.target.value)}>
              <option value="">Select…</option>
              {rows.map((v) => <option key={v.id} value={v.id}>v{v.versionNumber}{v.isCurrent ? ' (Current)' : ''}</option>)}
            </select>
          </label>
          <Button type="button" variant="primary" disabled={!fromId || !toId || fromId === toId || diffBusy} onClick={() => void compare()}>{diffBusy ? 'Comparing…' : 'Compare'}</Button>
        </div>
        {diffError && <Alert variant="error">{diffError}</Alert>}
        {diff && (
          <div role="region" aria-label="Version comparison">
            <p>Comparing <strong>v{diff.from.versionNumber}</strong> with <strong>v{diff.to.versionNumber}</strong>. {diff.summary}</p>
            {diff.fields.length === 0 ? <p className="so-text-muted">No differences.</p> : (
              <div className="so-table-scroll">
                <table className="so-table" aria-label="Changed fields">
                  <thead><tr><th scope="col">Field</th><th scope="col">Previous (v{diff.from.versionNumber})</th><th scope="col">Updated (v{diff.to.versionNumber})</th></tr></thead>
                  <tbody>
                    {diff.fields.map((f) => (
                      <tr key={f.field}>
                        <th scope="row">{f.field}</th>
                        <td className="so-km__prev">{f.previous ?? '—'}</td>
                        <td className="so-km__new">{f.updated ?? '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        )}
      </section>

      {showActivity && (
        <section aria-label="Activity history">
          <h4 className="so-card__title">Activity history</h4>
          {activity.loading && !activity.data && <div className="so-skeleton" role="status" aria-label="Loading activity" />}
          {activity.error && <Alert variant="error">{activity.error}</Alert>}
          {activity.data && activity.data.length === 0 && <p className="so-text-muted">No activity recorded.</p>}
          {activity.data && activity.data.length > 0 && (
            <ul className="so-rec__activity">
              {activity.data.map((a) => <li key={a.id}><strong>{recLabel(a.kind)}</strong> · {a.actor ?? 'System'} · {formatDateTime(a.at)}</li>)}
            </ul>
          )}
        </section>
      )}

      {viewing && <VersionDialog websiteId={websiteId} recommendationId={recommendationId} version={viewing} onClose={() => setViewing(null)} />}
      {restoring && (
        <ConfirmDialog title={`Restore version ${restoring.versionNumber}?`} confirmLabel="Restore" busyLabel="Restoring…" busy={action.busy} error={action.error}
          onConfirm={() => void confirmRestore()} onClose={() => setRestoring(null)}>
          <p>Restoring creates a <strong>new version</strong> with the content of v{restoring.versionNumber}. No history is deleted, and your live website is not changed.</p>
        </ConfirmDialog>
      )}
    </div>
  );
}

function VersionDialog({ websiteId, recommendationId, version, onClose }: { websiteId: string; recommendationId: string; version: RecVersion; onClose: () => void }) {
  const req = useRequest(`version|${recommendationId}|${version.id}`, (signal) => getRecommendationVersion(websiteId, recommendationId, version.id, signal));
  const v = req.data ?? version;
  return (
    <Dialog title={`Version ${version.versionNumber}`} onClose={onClose}>
      {req.error && <Alert variant="error">{req.error}</Alert>}
      <dl className="so-rec__facts">
        <dt>Changed by</dt><dd>{v.changedBy ?? 'Unavailable'}</dd>
        <dt>Updated</dt><dd>{formatDateTime(v.changedAt)}</dd>
        <dt>Source</dt><dd>{recLabel(v.source)}</dd>
        <dt>Status</dt><dd>{recLabel(v.status)}</dd>
        <dt>Content</dt><dd className="so-rec__text">{v.preview ?? v.summary ?? 'Unavailable'}</dd>
      </dl>
      <div className="so-dialog__foot"><Button onClick={onClose}>Close</Button></div>
    </Dialog>
  );
}
