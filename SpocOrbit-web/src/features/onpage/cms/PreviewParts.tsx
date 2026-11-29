import type { CmsPreviewItem, CmsValidation } from '../../../types/cms';
import { Card } from '../../../components/Card';
import { CmsStatusBadge } from './Bits';
import { diffWords, humanize } from './lib';

// DG-ON-015: before/after comparison and the validation result list, shared by the preview and approval pages.

/** Two clearly separated panels (stacked on small screens). Changed words are wrapped in <mark>, so they are not colour-only. */
export function DiffPanel({ item }: { item: CmsPreviewItem }) {
  const parts = diffWords(item.before, item.proposed);
  return (
    <Card size="sm">
      <h3 className="so-cms__diff-title">{humanize(item.fieldName)} <span className="so-text-muted">· {item.pageUrl}</span></h3>
      <div className="so-cms__diff">
        <section aria-label={`Current value of ${item.fieldName} on ${item.pageUrl}`}>
          <h4 className="so-cms__diff-head">Current Value</h4>
          <p className="so-cms__value">{item.before ?? '—'}</p>
        </section>
        <section aria-label={`Proposed value of ${item.fieldName} on ${item.pageUrl}`}>
          <h4 className="so-cms__diff-head">Proposed Value</h4>
          <p className="so-cms__value">
            {item.proposed === null ? '—' : parts.map((p, i) => (p.changed ? <mark key={i}>{p.text}</mark> : <span key={i}>{p.text}</span>))}
          </p>
        </section>
      </div>
      {item.latestCmsValue !== null && (
        <p className="so-cms__latest"><strong>Latest CMS value:</strong> {item.latestCmsValue}</p>
      )}
    </Card>
  );
}

export function PreviewDetailsTable({ items }: { items: CmsPreviewItem[] }) {
  return (
    <div className="so-table-scroll">
      <table className="so-table" aria-label="Preview details">
        <thead>
          <tr>
            <th scope="col">Field</th><th scope="col">Type</th><th scope="col">Before</th><th scope="col">Proposed</th>
            <th scope="col">Validation</th><th scope="col">CMS Compatibility</th>
          </tr>
        </thead>
        <tbody>
          {items.map((i) => (
            <tr key={i.recommendationId}>
              <td>{humanize(i.fieldName)}</td>
              <td>{humanize(i.recommendationType)}</td>
              <td>{i.before ?? '—'}</td>
              <td>{i.proposed ?? '—'}</td>
              <td><CmsStatusBadge status={i.validation} />{i.validationMessage && <div className="so-text-muted">{i.validationMessage}</div>}</td>
              <td>{i.compatibility}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

export function ValidationPanel({ result }: { result: CmsValidation }) {
  return (
    <Card size="sm">
      <h3 className="so-cms__diff-title">Validation result</h3>
      <div role="status" aria-live="polite">
        <CmsStatusBadge status={result.conflict ? 'ConflictDetected' : result.valid ? 'Valid' : 'Invalid'} />
      </div>
      <ul className="so-cms__checks">
        {result.checks.map((c, i) => (
          <li key={`${c.check}-${i}`}><CmsStatusBadge status={c.status} /> <strong>{humanize(c.check)}</strong>{c.message ? `: ${c.message}` : ''}</li>
        ))}
      </ul>
    </Card>
  );
}
