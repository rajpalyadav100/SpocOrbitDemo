import { describe, it, expect, vi, beforeEach } from 'vitest';
import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { renderAt } from './auditSchedule/testRender';
import { OnPageSettingsPage } from './OnPageSettingsPage';
import * as fx from './crawlDiscovery.fixtures';
import { settings, WID } from './settings/settings.fixtures';

vi.mock('../../api/websitesApi', () => ({ listWebsites: vi.fn() }));
vi.mock('../../api/crawlApi', () => ({ startCrawl: vi.fn(), getCrawlJob: vi.fn() }));
vi.mock('../../api/crawlSettingsApi', () => ({ getCrawlSettings: vi.fn(), updateCrawlSettings: vi.fn() }));
vi.mock('../../api/verificationApi', () => ({ newIdempotencyKey: vi.fn(() => 'test-key') }));

import { listWebsites } from '../../api/websitesApi';
import { startCrawl } from '../../api/crawlApi';
import { getCrawlSettings, updateCrawlSettings } from '../../api/crawlSettingsApi';

const PATH = '/on-page-seo/settings';
const START = `${PATH}?websiteId=${WID}`;
const render = (roles: string[] = ['Owner']) => renderAt(<OnPageSettingsPage />, PATH, START, roles);
const saveButton = () => screen.getByRole('button', { name: /Save Settings/ });

describe('OnPageSettingsPage (DG-ON-016-FE)', () => {
  beforeEach(() => {
    vi.mocked(listWebsites).mockReset().mockResolvedValue([fx.website()]);
    vi.mocked(getCrawlSettings).mockReset().mockResolvedValue(settings());
    vi.mocked(updateCrawlSettings).mockReset();
    vi.mocked(startCrawl).mockReset();
  });

  it('adds Settings as the final, active tab and loads the saved settings for the selected website', async () => {
    render();
    // GAP-02: the tab links carry ?websiteId only once the website list has loaded, so check them after the settings appear.
    expect(await screen.findByTestId('next-run')).toHaveTextContent('23 Nov 2026 at 02:00 AM');
    const tabs = within(screen.getByRole('navigation', { name: 'On-Page SEO sections' })).getAllByRole('link');
    const last = tabs[tabs.length - 1];
    expect(last).toHaveTextContent('Settings');
    expect(last).toHaveAttribute('aria-current', 'page');
    expect(last).toHaveAttribute('href', `${PATH}?websiteId=${WID}`);
    expect(tabs[tabs.length - 2]).toHaveTextContent('Website changes');

    expect(getCrawlSettings).toHaveBeenCalledWith(WID);
    expect(screen.getByLabelText('Day of week')).toHaveValue('Monday');
    expect(screen.getByRole('switch', { name: 'Respect robots.txt' })).toBeDisabled();
    expect(screen.getByText('Plan limit: 25 pages per website')).toBeInTheDocument();
  });

  it('shows only executable registry modules, never supporting pages, and Select all / Clear all skip unavailable ones', async () => {
    render();
    const tech = await screen.findByRole('checkbox', { name: /Technical SEO & Indexability/ });
    const meta = screen.getByRole('checkbox', { name: /Metadata & Headings/ });
    const keyword = screen.getByRole('checkbox', { name: /Keyword Mapping/ });
    expect(keyword).toBeDisabled();
    expect(screen.getByText(/Upgrade your plan to run Keyword Mapping/)).toBeInTheDocument();
    expect(screen.queryByRole('checkbox', { name: /Audit Monitoring/ })).not.toBeInTheDocument();
    for (const page of [/^Overview/, /Crawl & Discovery/, /Page Facts/, /^Reports/, /Website Changes/i]) {
      expect(screen.queryByRole('checkbox', { name: page })).not.toBeInTheDocument();
    }

    fireEvent.click(screen.getByRole('checkbox', { name: 'Clear all modules' }));
    expect(tech).not.toBeChecked();
    expect(meta).not.toBeChecked();
    fireEvent.click(screen.getByRole('checkbox', { name: 'Select all modules' }));
    expect(tech).toBeChecked();
    expect(meta).toBeChecked();
    expect(keyword).not.toBeChecked();
  });

  it('saves the changed schedule and shows the next run returned by the backend', async () => {
    vi.mocked(updateCrawlSettings).mockResolvedValue(settings({
      version: 'v2',
      schedule: { ...settings().schedule, frequency: 'Daily', dayOfWeek: null, nextRunAt: '2026-11-22T02:00:00' },
    }));
    render();
    fireEvent.change(await screen.findByLabelText('Frequency'), { target: { value: 'Daily' } });
    expect(screen.queryByLabelText('Day of week')).not.toBeInTheDocument();
    expect(screen.getByText(/You have unsaved changes/)).toBeInTheDocument();

    fireEvent.click(saveButton());
    await waitFor(() => expect(screen.getByTestId('next-run')).toHaveTextContent('22 Nov 2026 at 02:00 AM'));
    expect(updateCrawlSettings).toHaveBeenCalledWith(WID, 'v1', expect.objectContaining({
      schedule: { enabled: true, frequency: 'Daily', dayOfWeek: null, timeOfDay: '02:00', timezone: 'Website' },
      modules: ['TechnicalSeo', 'MetadataHeadings'],
    }));
    expect(screen.getByText('Settings saved.')).toBeInTheDocument();
    expect(screen.queryByText(/You have unsaved changes/)).not.toBeInTheDocument();
  });

  it('blocks a page limit above the plan allowance without calling the API', async () => {
    render();
    fireEvent.change(await screen.findByLabelText(/Maximum pages per crawl/), { target: { value: '30' } });
    fireEvent.click(saveButton());
    expect(await screen.findByText('Your plan allows at most 25 pages per crawl.')).toBeInTheDocument();
    expect(screen.getByLabelText(/Maximum pages per crawl/)).toHaveAttribute('aria-invalid', 'true');
    expect(updateCrawlSettings).not.toHaveBeenCalled();
  });

  it('keeps the input and shows the backend error when saving fails', async () => {
    vi.mocked(updateCrawlSettings).mockRejectedValue({ response: { status: 422, data: { errors: { timeOfDay: ['Time is not supported.'] } } } });
    render();
    fireEvent.change(await screen.findByLabelText('Frequency'), { target: { value: 'Daily' } });
    fireEvent.click(saveButton());
    expect(await screen.findByText('Time is not supported.')).toBeInTheDocument();
    expect(screen.getByLabelText('Frequency')).toHaveValue('Daily');
  });

  it('DG-ON-017-FE: saves email report events and recipients without changing the other settings', async () => {
    vi.mocked(updateCrawlSettings).mockResolvedValue(settings({ version: 'v2' }));
    render();
    fireEvent.click(await screen.findByRole('switch', { name: 'After a manual crawl' }));
    fireEvent.change(screen.getByLabelText('Add recipient email'), { target: { value: 'seo@spocorbit.com' } });
    fireEvent.click(screen.getByRole('button', { name: 'Add recipient' }));
    expect(screen.getByText(/You have unsaved changes/)).toBeInTheDocument();

    fireEvent.click(saveButton());
    await waitFor(() => expect(screen.queryByText(/You have unsaved changes/)).not.toBeInTheDocument());
    const s = settings();
    expect(updateCrawlSettings).toHaveBeenCalledWith(WID, 'v1', expect.objectContaining({
      schedule: { enabled: true, frequency: 'Weekly', dayOfWeek: 'Monday', timeOfDay: '02:00', timezone: 'Website' },
      modules: ['TechnicalSeo', 'MetadataHeadings'],
      scope: expect.objectContaining({ source: 'WebsiteUrl', maxPages: 25, maxDepth: 3 }),
      execution: { skipUnchanged: true, avoidOverlap: true, retryFailedPages: true, stopAtPlanLimit: true },
      notifications: { crawlCompleted: true, crawlFailed: true, planLimitReached: false },
      emailReport: {
        events: { ...s.emailReport!.events, manualCompleted: true },
        recipients: ['owner@spocorbit.com', 'seo@spocorbit.com'],
      },
    }));
  });

  it('asks before leaving with unsaved changes', async () => {
    render();
    fireEvent.change(await screen.findByLabelText('Frequency'), { target: { value: 'Daily' } });
    fireEvent.click(screen.getByRole('link', { name: /Overview/ }));
    expect(screen.getByText('Discard unsaved changes?')).toBeInTheDocument();
    expect(screen.queryByText('navigated')).not.toBeInTheDocument();
  });

  it('Run Crawl Now shows the accepted job with a link, and the already-running response', async () => {
    vi.mocked(startCrawl).mockResolvedValueOnce({ ...fx.runningJob, id: 'job-9', status: 'Pending' });
    render();
    fireEvent.click(await screen.findByRole('button', { name: /Run Crawl Now/ }));
    expect(await screen.findByText('job-9')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'View in Crawl & Discovery' })).toHaveAttribute('href', `/on-page-seo/crawl-discovery?websiteId=${WID}`);
    expect(startCrawl).toHaveBeenCalledWith(WID, 'test-key');

    vi.mocked(startCrawl).mockRejectedValueOnce({ response: { status: 409, data: { errors: { activeJobId: ['job-1'] } } } });
    fireEvent.click(screen.getByRole('button', { name: /Run Crawl Now/ }));
    expect(await screen.findByText(/A crawl is already running for this website/)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'View active crawl' })).toBeInTheDocument();
  });

  it('is read-only for members', async () => {
    render(['Member']);
    expect(await screen.findByText(/only organization owners and admins can change them/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Save Settings/ })).not.toBeInTheDocument();
    expect(screen.getByLabelText('Frequency')).toBeDisabled();
    expect(screen.getByRole('switch', { name: 'Enable automatic crawling' })).toBeDisabled();
    expect(screen.getByRole('switch', { name: 'After a scheduled crawl' })).toBeDisabled();
    expect(screen.queryByLabelText('Add recipient email')).not.toBeInTheDocument();
  });

  it('shows the default-settings notice and the empty notification state', async () => {
    vi.mocked(getCrawlSettings).mockResolvedValue(settings({ isDefault: true, notifications: null, emailReport: null }));
    render();
    expect(await screen.findByText(/These are the default settings/)).toBeInTheDocument();
    expect(screen.getByText('No notification preferences available')).toBeInTheDocument();
    expect(screen.queryByRole('group', { name: 'Email crawl report' })).not.toBeInTheDocument();
  });
});
