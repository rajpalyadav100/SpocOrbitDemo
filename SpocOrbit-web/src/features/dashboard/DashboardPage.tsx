import { useState } from 'react';
import { PageHeader } from '../../components/PageHeader';
import { Breadcrumbs } from '../../components/Breadcrumbs';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Calendar, House } from '../../components/icons';
import type { DashboardRange } from '../../types/dashboard';
import { useDashboardData } from './useDashboardData';
import { MetricCards } from './MetricCards';
import { SeoHealthCard } from './SeoHealthCard';
import { IssuesTrendCard } from './IssuesTrendCard';
import { QuickActions } from './QuickActions';
import { WebsiteOverview } from './WebsiteOverview';
import { RecentActivity } from './RecentActivity';
import { ExploreModules } from './ExploreModules';
import { RANGE_OPTIONS, formatPeriod } from './dashboardUtils';

/** FE-DASH-001: main dashboard. Every figure comes from an API; sections load and fail independently. */
export function DashboardPage() {
  const [range, setRange] = useState<DashboardRange>(30);
  const { data, retry } = useDashboardData(range);

  const hasWebsites = data.websites.status === 'ready' && data.websites.data ? data.websites.data.some((w) => w.status !== 'Archived') : null;
  const everythingFailed = [data.websites, data.problems, data.plan].every((w) => w.status === 'error');

  return (
    <div className="so-dash">
      <Breadcrumbs items={[{ label: 'Home' }]} />
      <PageHeader
        icon={<House size={30} />}
        title="Dashboard"
        description="Get a quick overview of your websites, SEO health, issues and growth opportunities."
        actions={
          <div className="so-dash__range">
            <Calendar aria-hidden="true" size={16} />
            <label htmlFor="dash-range" className="so-dash__range-label">Date range</label>
            <select id="dash-range" className="form-select so-dash__range-select" value={range} onChange={(e) => setRange(Number(e.target.value) as DashboardRange)}>
              {RANGE_OPTIONS.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
            </select>
            <span className="so-dash__range-period" aria-live="polite">{formatPeriod(range)}</span>
          </div>
        }
      />

      {everythingFailed ? (
        <div className="so-dash__banner">
          <Alert variant="error">The dashboard could not be loaded. {data.websites.error}</Alert>
          <Button variant="primary" onClick={retry}>Retry</Button>
        </div>
      ) : null}

      <MetricCards data={data} />

      <div className="so-dash__row so-dash__row--top">
        <SeoHealthCard state={data.health} onRetry={retry} />
        <IssuesTrendCard state={data.trend} range={range} onRetry={retry} />
        <QuickActions hasWebsites={hasWebsites} />
      </div>

      <div className="so-dash__row so-dash__row--mid">
        <WebsiteOverview websites={data.websites} health={data.health} problems={data.problems} onRetry={retry} />
        <RecentActivity state={data.scans} onRetry={retry} />
      </div>

      <ExploreModules />
    </div>
  );
}
