import { useEffect, useState } from 'react';
import { Alert } from '../../../components/Alert';
import { Button } from '../../../components/Button';
import { Dialog } from '../../../components/Dialog';
import { toErrorMessage } from '../../../api/client';
import { listTechnicalRules, updateTechnicalRule } from '../../../api/technicalSeoApi';
import type { TechSeverity, TechnicalRule } from '../../../types/technicalSeo';
import { SEVERITIES } from './lib';

// DG-ON-004: rule configuration. Everyone can view; only Owners and Admins can change severity or enabled
// (rule codes are fixed and rules cannot be created here).

interface Props {
  websiteId: string;
  canEdit: boolean;
  onClose: () => void;
  /** Called after a rule was saved so the results can refresh. */
  onChanged: () => void;
}

export function RulesDialog({ websiteId, canEdit, onClose, onChanged }: Props) {
  const [rules, setRules] = useState<TechnicalRule[] | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [saving, setSaving] = useState<string | null>(null);
  const [saveError, setSaveError] = useState<string | null>(null);

  useEffect(() => {
    let live = true;
    listTechnicalRules(websiteId)
      .then((r) => { if (live) setRules(r); })
      .catch((e) => { if (live) setLoadError(toErrorMessage(e)); });
    return () => { live = false; };
  }, [websiteId]);

  const save = async (rule: TechnicalRule, patch: Partial<Pick<TechnicalRule, 'currentSeverity' | 'enabled'>>) => {
    if (saving) return;
    setSaving(rule.code);
    setSaveError(null);
    const next = { severity: patch.currentSeverity ?? rule.currentSeverity, enabled: patch.enabled ?? rule.enabled };
    try {
      const updated = await updateTechnicalRule(websiteId, rule.code, next);
      setRules((rs) => rs?.map((r) => (r.code === updated.code ? updated : r)) ?? rs);
      onChanged();
    } catch (e) {
      setSaveError(toErrorMessage(e));
    } finally {
      setSaving(null);
    }
  };

  return (
    <Dialog title="Technical SEO rules" onClose={onClose}>
      <div className="so-tech__rules">
        {!canEdit && <p className="so-text-muted so-small">You can view rule settings. Only Owners and Admins can change them.</p>}
        {loadError && <Alert variant="error">{loadError}</Alert>}
        {saveError && <Alert variant="error">{saveError}</Alert>}
        {!rules && !loadError && <div className="so-skeleton" role="status" aria-label="Loading rules" />}
        {rules && rules.length === 0 && <div className="so-empty"><div className="so-empty__title">No rules available</div></div>}
        {rules && rules.length > 0 && (
          <div className="so-table-scroll">
            <table className="so-table so-pf__table" aria-label="Technical SEO rules">
              <thead>
                <tr>
                  <th scope="col">Rule Code</th><th scope="col">Rule Name</th><th scope="col">Category</th><th scope="col">Default Severity</th>
                  <th scope="col">Current Severity</th><th scope="col">Version</th><th scope="col">Enabled</th>
                </tr>
              </thead>
              <tbody>
                {rules.map((r) => (
                  <tr key={r.code}>
                    <td>{r.code}</td>
                    <td>{r.name}</td>
                    <td>{r.category}</td>
                    <td>{r.defaultSeverity}</td>
                    <td>
                      {canEdit ? (
                        <select
                          aria-label={`Current severity for ${r.code}`}
                          value={r.currentSeverity}
                          disabled={saving === r.code}
                          onChange={(e) => void save(r, { currentSeverity: e.target.value as TechSeverity })}
                        >
                          {SEVERITIES.map((s) => <option key={s} value={s}>{s}</option>)}
                        </select>
                      ) : r.currentSeverity}
                    </td>
                    <td>{r.version}</td>
                    <td>
                      {canEdit ? (
                        <label className="so-tech__toggle">
                          <input type="checkbox" checked={r.enabled} disabled={saving === r.code} onChange={(e) => void save(r, { enabled: e.target.checked })} />
                          <span>{r.enabled ? 'Enabled' : 'Disabled'}</span>
                        </label>
                      ) : (r.enabled ? 'Enabled' : 'Disabled')}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        <div className="so-dialog__foot">
          <Button type="button" onClick={onClose}>Close</Button>
        </div>
      </div>
    </Dialog>
  );
}
