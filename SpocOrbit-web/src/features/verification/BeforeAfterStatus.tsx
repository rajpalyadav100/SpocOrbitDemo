import type { VerificationRun } from '../../types/verification';
import { useMediaQuery } from '../problems/hooks';
import { formatDate } from '../problems/lib/labels';
import { VERIFY_COPY } from './copy';
import { beforeAfterRows } from './lib';

/** Before/after comparison: a real table with a caption; a definition list per row below 768 px. Changes carry a text marker. */
export function BeforeAfterStatus({ run }: { run: VerificationRun }) {
  const narrow = useMediaQuery('(max-width: 767px)');
  const rows = beforeAfterRows(run, formatDate);
  const marker = (changed: boolean) => (changed ? <> <strong>({VERIFY_COPY.changed})</strong></> : null);

  if (narrow) {
    return (
      <section aria-label={VERIFY_COPY.beforeAfterCaption} className="so-verify__compare">
        {rows.map((r) => (
          <dl key={r.label} className="so-verify__compare-row">
            <dt>{r.label}</dt>
            <dd>Before: {r.before}</dd>
            <dd>After: {r.after}{marker(r.changed)}</dd>
          </dl>
        ))}
      </section>
    );
  }

  return (
    <div className="so-table-scroll so-verify__compare">
      <table className="so-table">
        <caption className="visually-hidden">{VERIFY_COPY.beforeAfterCaption}</caption>
        <thead>
          <tr><th scope="col"><span className="visually-hidden">Item</span></th><th scope="col">Before</th><th scope="col">After</th></tr>
        </thead>
        <tbody>
          {rows.map((r) => (
            <tr key={r.label}>
              <th scope="row">{r.label}</th>
              <td>{r.before}</td>
              <td>{r.after}{marker(r.changed)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
