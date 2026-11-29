import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Card } from '../../components/Card';
import { Button } from '../../components/Button';
import { Alert } from '../../components/Alert';
import { toErrorMessage } from '../../api/client';
import { getCrawlStatus, startCrawl, cancelCrawl } from '../../api/crawlApi';
import { updateWebsite } from '../../api/websitesApi';
import type { Website } from '../../types/website';
import type { CrawlStatus } from '../../types/crawl';
import { ONPAGE_SETTINGS_PATH, crawlPageView, pagesOfLimit, withWebsite } from '../onpage/lib';
import { PlanLimitNotice } from '../onpage/components/PlanLimitNotice';

interface Props {
  website: Website;
  onClose: () => void;
}

/** How often an active (Pending / Running) crawl is re-checked. */
const CRAWL_POLL_MS = 4000;

function fmt(dt: string | null | undefined): string {
  return dt ? new Date(dt).toLocaleString() : '—';
}

function stateClass(status: string): string {
  return `so-badge so-badge--${status.toLowerCase()}`;
}

function duration(startedAt: string | null, completedAt: string | null): string | null {
  if (!startedAt || !completedAt) return null;
  const ms = new Date(completedAt).getTime() - new Date(startedAt).getTime();
  if (ms < 0) return null;
  const s = Math.round(ms / 1000);
  if (s < 60) return `${s}s`;
  const m = Math.floor(s / 60);
  return `${m}m ${s % 60}s`;
}

export function CrawlStatusPanel({ website, onClose }: Props) {
  const [status, setStatus] = useState<CrawlStatus | null>(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [renderMode, setRenderMode] = useState(website.renderMode);

  const load = () => {
    setLoading(true);
    getCrawlStatus(website.id)
      .then(setStatus)
      .catch((e) => setError(toErrorMessage(e)))
      .finally(() => setLoading(false));
  };

  useEffect(load, [website.id]);

  // While a crawl is queued or running, re-check quietly (no "Loading…" flash) so the panel moves to Completed / Failed on its
  // own instead of staying on "Queued" until it is reopened. Stops once the job reaches a final state or the panel closes.
  const latestStatus = status?.latestJob?.status;
  const polling = latestStatus === 'Pending' || latestStatus === 'Running';
  useEffect(() => {
    if (!polling) return undefined;
    let cancelled = false;
    const timer = window.setInterval(() => {
      getCrawlStatus(website.id)
        .then((s) => { if (!cancelled) { setStatus(s); setError(null); } })
        .catch(() => undefined); // a missed poll is retried on the next tick; the Refresh button still reports errors
    }, CRAWL_POLL_MS);
    return () => { cancelled = true; window.clearInterval(timer); };
  }, [polling, website.id]);

  const run = async () => {
    setBusy(true);
    setError(null);
    try {
      await startCrawl(website.id);
      load();
    } catch (e) {
      setError(toErrorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  const cancel = async () => {
    if (!status?.latestJob) return;
    setBusy(true);
    setError(null);
    try {
      await cancelCrawl(website.id, status.latestJob.id);
      load();
    } catch (e) {
      setError(toErrorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  const toggleRender = async () => {
    const next = renderMode === 'JavaScript' ? 'Http' : 'JavaScript';
    setBusy(true);
    setError(null);
    try {
      const updated = await updateWebsite(website.id, { renderMode: next });
      setRenderMode(updated.renderMode);
    } catch (e) {
      setError(toErrorMessage(e));
    } finally {
      setBusy(false);
    }
  };

  const latest = status?.latestJob;
  const active = latest && (latest.status === 'Pending' || latest.status === 'Running');
  // GAP-09: a disabled schedule keeps its frequency, so only an enabled one is shown as Daily/Weekly.
  const currentFreq = status?.schedule?.enabled ? status.schedule.frequency : 'Manual';
  // FE-CRAWL-LIMIT-001: the latest job's own fetched count and plan limit (shared On-Page helper).
  const view = crawlPageView(latest);
  const fetched = view.fetched ?? 0;

  return (
    <Card>
      <div className="so-verify__head">
        <h3 className="so-card__title mb-0">Crawl status — {website.name}</h3>
        <button type="button" className="so-btn so-btn--ghost so-btn--sm" onClick={onClose}>Close</button>
      </div>

      {loading && <p className="so-text-muted mb-0">Loading crawl status…</p>}
      {error && <Alert variant="error">{error}</Alert>}

      {!loading && status && (
        <>
          <div className="so-crawl__grid">
            <div>
              <div className="so-text-muted so-small">Latest state</div>
              <div>{latest ? <span className={stateClass(latest.status)}>{latest.status}</span> : <span className="so-text-muted">No crawls yet</span>}</div>
            </div>
            <div>
              <div className="so-text-muted so-small">Last crawl</div>
              <div className="so-crawl__value">{fmt(status.lastCrawlAt)}</div>
            </div>
            <div>
              <div className="so-text-muted so-small">Next scheduled</div>
              <div className="so-crawl__value">{fmt(status.schedule?.nextRunAt)}</div>
            </div>
          </div>

          {latest && (
            <div className="so-crawl__result">
              {active ? (
                <div className="so-crawl__progress">
                  <span className="so-spinner" aria-hidden="true" />
                  <span>
                    {latest.status === 'Pending'
                      ? 'Queued — waiting for a crawl worker to pick this up…'
                      : `Crawling… ${fetched} page${fetched === 1 ? '' : 's'} fetched so far.`}
                  </span>
                </div>
              ) : latest.status === 'Completed' ? (
                <div className="so-crawl__summary">
                  Pages fetched in this crawl: <strong>{pagesOfLimit(fetched, view.limit)}</strong>
                  {duration(latest.startedAt, latest.completedAt) ? ` in ${duration(latest.startedAt, latest.completedAt)}` : ''}.
                  <PlanLimitNotice view={view} />
                </div>
              ) : latest.status === 'Failed' ? (
                <Alert variant="error">Last crawl failed{latest.error ? `: ${latest.error}` : '.'}</Alert>
              ) : latest.status === 'Cancelled' ? (
                <div className="so-text-muted">Last crawl was cancelled.</div>
              ) : null}
            </div>
          )}

          <div className="so-crawl__actions">
            {active ? (
              <Button variant="danger" onClick={cancel} disabled={busy}>Cancel crawl</Button>
            ) : (
              <Button variant="primary" onClick={run} disabled={busy}>{busy ? 'Starting…' : 'Start crawl'}</Button>
            )}
            <button type="button" className="so-btn so-btn--ghost so-btn--sm" onClick={load} disabled={busy}>Refresh</button>
          </div>

          <div className="so-monitor">
            <div className="so-monitor__row">
              <div>
                <div className="so-monitor__title">Scan frequency</div>
                <div className="so-text-muted so-small">
                  {currentFreq === 'Manual'
                    ? 'Manual — crawls run only when you start them.'
                    : `${currentFreq} — next scan ${fmt(status.schedule?.nextRunAt)}`}
                </div>
              </div>
              {/* GAP-09: schedules are changed on the On-Page SEO Settings page only (PUT crawl-settings). */}
              <Link to={withWebsite(ONPAGE_SETTINGS_PATH, website.id)} className="so-btn so-btn--ghost so-btn--sm">Manage schedule</Link>
            </div>

            <div className="so-monitor__row">
              <div>
                <div className="so-monitor__title">JavaScript rendering</div>
                <div className="so-text-muted so-small">
                  {renderMode === 'JavaScript'
                    ? 'On — pages are rendered in a headless browser (Playwright) before analysis.'
                    : 'Off — pages are fetched as plain HTML (faster).'}
                </div>
              </div>
              <button
                type="button"
                role="switch"
                aria-checked={renderMode === 'JavaScript'}
                className={`so-switch${renderMode === 'JavaScript' ? ' so-switch--on' : ''}`}
                disabled={busy}
                onClick={toggleRender}
              >
                <span className="so-switch__knob" />
              </button>
            </div>
          </div>
        </>
      )}
    </Card>
  );
}
