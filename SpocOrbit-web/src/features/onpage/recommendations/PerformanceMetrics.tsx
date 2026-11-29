import { Card } from '../../../components/Card';
import { FlaskConical, Gauge, Users } from '../../../components/icons';
import type { RecPerformanceMetric } from '../../../types/recommendations';
import { formatDateTime } from '../lib';
import { metricText, splitMetrics } from './lib';

// FE-ON-011.9: performance metrics as the backend measured them. Lab (simulated) and Field (real users) are separate panels with their own labels and are
// never merged or averaged. A missing value reads "Unavailable", never 0.

function Panel({ kind, rows }: { kind: 'Lab' | 'Field'; rows: RecPerformanceMetric[] }) {
  const Icon = kind === 'Lab' ? FlaskConical : Users;
  return (
    <section className={`so-rec__metrics so-rec__metrics--${kind.toLowerCase()}`} aria-label={`${kind} data`}>
      <h4 className="so-rec__metrics-title"><Icon size={16} aria-hidden="true" /> {kind} data <span className="so-rec__kind">{kind === 'Lab' ? 'Simulated test' : 'Real users'}</span></h4>
      {rows.length === 0 ? (
        <p className="so-text-muted mb-0">Unavailable: no {kind.toLowerCase()} measurement was returned for this page.</p>
      ) : (
        <div className="so-table-scroll">
          <table className="so-table" aria-label={`${kind} performance metrics`}>
            <thead>
              <tr><th scope="col">Metric</th><th scope="col">Value</th><th scope="col">Source</th><th scope="col">Device</th><th scope="col">Measured</th></tr>
            </thead>
            <tbody>
              {rows.map((m) => (
                <tr key={`${m.kind}|${m.name}|${m.device ?? ''}|${m.measuredAt ?? ''}`}>
                  <th scope="row">{m.name}</th>
                  <td>{metricText(m.value, m.unit)}</td>
                  <td>{m.source ?? <span className="so-text-muted">Unavailable</span>}</td>
                  <td>{m.device ?? <span className="so-text-muted">Unavailable</span>}</td>
                  <td>{m.measuredAt ? formatDateTime(m.measuredAt) : <span className="so-text-muted">Unavailable</span>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}

export function PerformanceMetrics({ metrics }: { metrics: RecPerformanceMetric[] | null | undefined }) {
  const { lab, field } = splitMetrics(metrics ?? []);
  return (
    <Card>
      <h3 className="so-card__title"><Gauge size={18} aria-hidden="true" /> Performance metrics</h3>
      <div className="so-rec__metrics-grid">
        <Panel kind="Lab" rows={lab} />
        <Panel kind="Field" rows={field} />
      </div>
    </Card>
  );
}
