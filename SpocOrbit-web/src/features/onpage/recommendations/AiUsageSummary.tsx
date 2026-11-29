import { Button } from '../../../components/Button';
import { Card } from '../../../components/Card';
import { ProgressBar } from '../../../components/ProgressBar';
import type { RecAiUsage } from '../../../types/recommendations';
import { formatDateTime, formatNumber } from '../lib';

// FE-ON-011: AI credits as the server reports them. `null` (service unavailable) reads "unavailable", never 0 of 0.

interface Props {
  usage: RecAiUsage | null | undefined;
  title?: string;
  onViewDetails?: () => void;
}

export function AiUsageSummary({ usage, title = 'AI Usage (This Month)', onViewDetails }: Props) {
  return (
    <Card>
      <div className="so-onpage__card-head">
        <h3 className="so-card__title mb-0">{title}</h3>
        {onViewDetails && <Button type="button" onClick={onViewDetails}>View Usage</Button>}
      </div>
      {!usage ? (
        <p className="so-text-muted mb-0" role="status">AI usage is unavailable right now.</p>
      ) : (
        <>
          <p className="so-rec__usage-line mb-1"><strong>{formatNumber(usage.used)}</strong> / {formatNumber(usage.total)} credits ({Math.round(usage.percent)}%)</p>
          <ProgressBar label="AI credits used" percent={usage.percent} valueText={`${formatNumber(usage.used)} of ${formatNumber(usage.total)} credits used`} />
          <p className="so-text-muted so-small mt-2 mb-0">
            Plan: {usage.plan ?? 'Unavailable'} · Resets: {usage.resetsAt ? formatDateTime(usage.resetsAt) : 'Unavailable'}
            {usage.remaining <= 0 && <strong> · No credits remaining</strong>}
          </p>
        </>
      )}
    </Card>
  );
}
