import { Activity, CreditCard, Globe, TriangleAlert } from '../../components/icons';
import { StatCard } from '../../components/StatCard';
import type { DashboardData } from './useDashboardData';
import { UNAVAILABLE, fmtCount } from './dashboardUtils';

/** FE-DASH-001: the four headline cards, always in this order. A value only shows once its API has answered. */
export function MetricCards({ data }: { data: DashboardData }) {
  const { websites, problems, scans, plan } = data;
  const monitored = websites.status === 'ready' && websites.data ? websites.data.filter((w) => w.status === 'Active').length : null;
  const open = problems.status === 'ready' && problems.data ? problems.data.currentProblemCount : null;
  const weekly = scans.status === 'ready' && scans.data ? scans.data.weeklyScans : null;
  const planName = plan.status === 'ready' && plan.data ? plan.data : null;

  return (
    <section className="so-dash__metrics" aria-label="Key metrics">
      <StatCard label="Websites monitored" value={fmtCount(monitored)} icon={Globe} to="/websites" loading={websites.status === 'loading'} />
      <StatCard label="Open problems" value={fmtCount(open)} icon={TriangleAlert} to="/problems" loading={problems.status === 'loading'} />
      <StatCard label="Weekly scans" value={fmtCount(weekly)} icon={Activity} to="/history" loading={scans.status === 'loading'} />
      <StatCard
        label="Current plan"
        value={planName ?? UNAVAILABLE}
        icon={CreditCard}
        // A plan the user may not read is shown as unavailable and does not link to a page they cannot open.
        to={plan.status === 'forbidden' ? undefined : '/billing'}
        loading={plan.status === 'loading'}
      />
    </section>
  );
}
