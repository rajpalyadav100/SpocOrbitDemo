import { useId } from 'react';
import { CalendarClock } from '../../../components/icons';
import type { CrawlHistoryItem } from '../../../types/crawl';
import { auditLabel } from './lib';

interface Props {
  /** Runs of the selected website only. */
  runs: CrawlHistoryItem[];
  value: string;
  onChange: (auditId: string) => void;
}

/** Audit run dropdown: "AUD-20261112-F9E8D7C6 (12 Nov 2026, 09:24)". Native select, so it is keyboard and screen-reader ready. */
export function AuditSelector({ runs, value, onChange }: Props) {
  const id = useId();
  return (
    <div className="so-onpage__selector so-pf__audit">
      <label className="so-onpage__label" htmlFor={id}>Audit Run</label>
      <div className="so-pf__select-wrap">
        <CalendarClock size={16} className="so-onpage__select-icon" aria-hidden="true" />
        <select id={id} className="so-pf__select" value={value} onChange={(e) => onChange(e.target.value)}>
          {runs.map((r) => <option key={r.jobId} value={r.jobId}>{auditLabel(r, runs)}</option>)}
        </select>
      </div>
    </div>
  );
}
