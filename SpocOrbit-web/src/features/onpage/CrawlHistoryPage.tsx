import { Button } from '../../components/Button';
import { RefreshCw } from '../../components/icons';
import { listCrawlJobs } from '../../api/crawlApi';
import { getSeoOverview } from '../../api/seoApi';
import { useSelectedWebsite, useWebsiteData } from './hooks';
import { OnPageHeader } from './components/OnPageHeader';
import { WebsiteGate } from './components/WebsiteGate';
import { WebsiteSelector } from './components/WebsiteSelector';
import { RecentCrawlHistory } from './components/RecentCrawlHistory';

/** DG-ON-001-FE: Crawl History. The API returns the latest 50 jobs, so there is no pagination. */
export function CrawlHistoryPage() {
  const { websites, status, error: websitesError, website, selectWebsite, reloadWebsites } = useSelectedWebsite();
  const jobs = useWebsiteData(website?.id, listCrawlJobs);
  // Only used to show the issue total for the crawl the overview describes.
  const overview = useWebsiteData(website?.id, getSeoOverview);

  const latest = overview.data?.latestCrawl;
  const summary = overview.data?.summary;
  const issueTotal = latest && summary ? { jobId: latest.id, total: summary.totalIssues } : null;

  const refresh = () => {
    jobs.reload();
    overview.reload();
  };

  return (
    <div className="so-onpage">
      <OnPageHeader websiteId={website?.id} />
      <WebsiteGate status={status} error={websitesError} websiteCount={websites.length} onRetry={reloadWebsites}>
        {website && (
          <>
            <div className="so-onpage__toolbar">
              <WebsiteSelector websites={websites} value={website.id} onChange={selectWebsite} />
              <div className="so-onpage__actions">
                <Button className="so-onpage__btn" onClick={refresh}><RefreshCw size={16} />Refresh</Button>
              </div>
            </div>
            <RecentCrawlHistory
              websiteId={website.id}
              jobs={jobs.data ?? []}
              loading={jobs.loading}
              error={jobs.error}
              issueTotal={issueTotal}
              title="Crawl History"
            />
          </>
        )}
      </WebsiteGate>
    </div>
  );
}
