import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { useAppSelector } from '../../app/hooks';
import { Alert } from '../../components/Alert';
import { Button } from '../../components/Button';
import { Breadcrumbs } from '../../components/Breadcrumbs';
import { Card } from '../../components/Card';
import { House, Wrench } from '../../components/icons';
import { PageHeader } from '../../components/PageHeader';
import { toErrorMessage } from '../../api/client';
import { useProblemFilterOptions } from '../problems/hooks';
import { FIX_COPY } from './copy';
import { useDebouncedValue, useFixGroups, useFixSummary, useReviewMarks } from './hooks';
import { fixCenterPath } from './lib/routes';
import {
  FixGroupFilters, FixGroupList, FixPager, FixSummaryCards, ReviewMarksTable, type FixFilterValues,
} from './components/FixCenterParts';
import { DASHBOARD_PATH } from '../../routes/paths';

// FE-FIX-001: Fix Center. Tab, filters, sort and page all live in the URL; there is no Redux slice.

export const FIX_PAGE_SIZES = [5, 10, 25, 50] as const;
const FILTER_KEYS = ['websiteId', 'category', 'confidence', 'fixType', 'review', 'q', 'sort'] as const;

export function FixCenterPage() {
  const [sp, setSp] = useSearchParams();
  const navigate = useNavigate();
  const orgId = useAppSelector((s) => s.auth.user?.organizationId);
  const initialOrg = useRef(orgId);
  const options = useProblemFilterOptions();

  const tab = sp.get('tab') === 'review' ? 'review' : 'groups';
  const page = Math.max(1, Number(sp.get('page')) || 1);
  const values: FixFilterValues = {
    websiteId: sp.get('websiteId') ?? '', category: sp.get('category') ?? '', confidence: sp.get('confidence') ?? '',
    fixType: sp.get('fixType') ?? '', review: sp.get('review') ?? '', q: sp.get('q') ?? '', sort: sp.get('sort') ?? '',
  };
  const sizeParam = Number(sp.get('pageSize'));
  const pageSize = (FIX_PAGE_SIZES as readonly number[]).includes(sizeParam) ? sizeParam : undefined;
  const assignee = sp.get('assignee') === 'me' ? 'me' : 'all';

  /** Changing any filter resets the page. */
  const update = (patch: Record<string, string | undefined>, keepPage = false) => {
    const next = new URLSearchParams(sp);
    Object.entries(patch).forEach(([k, v]) => (v ? next.set(k, v) : next.delete(k)));
    if (!keepPage) next.delete('page');
    setSp(next);
  };

  // Another workspace has other fixes: back to /fix-center with the filters cleared.
  useEffect(() => {
    if (initialOrg.current !== orgId) navigate(fixCenterPath(), { replace: true });
  }, [orgId, navigate]);

  // GAP-09: ?websiteId preselects the Website filter only if it is one of the user's websites; otherwise
  // it is dropped and the default ("All websites") applies. If the options fail to load, the URL value is kept.
  useEffect(() => {
    if (!options || !values.websiteId) return;
    if (options.websites.some((w) => w.websiteId === values.websiteId)) return;
    const next = new URLSearchParams(sp);
    next.delete('websiteId');
    setSp(next, { replace: true });
  }, [options, values.websiteId, sp, setSp]);

  // Search: 300 ms debounce, at least 2 characters (or empty to clear).
  const [qInput, setQInput] = useState(values.q);
  const debouncedQ = useDebouncedValue(qInput, 300).trim();
  useEffect(() => {
    if (debouncedQ === values.q) return;
    if (debouncedQ.length === 0 || debouncedQ.length >= 2) update({ q: debouncedQ });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [debouncedQ]);

  const summaryQ = useFixSummary(values.websiteId || undefined);
  const groupsQ = useFixGroups({
    websiteId: values.websiteId, category: values.category, confidence: values.confidence, fixType: values.fixType,
    review: values.review, q: values.q, sort: values.sort || undefined, page, pageSize,
  });
  const marksQ = useReviewMarks({ websiteId: values.websiteId, assignee: assignee === 'me' ? 'me' : undefined, page });

  const hasFilters = FILTER_KEYS.some((k) => k !== 'sort' && sp.get(k));
  const clear = () => { setQInput(''); setSp(tab === 'review' ? new URLSearchParams({ tab: 'review' }) : new URLSearchParams()); };
  const applyFilter = (patch: Partial<FixFilterValues>) => {
    if (patch.q !== undefined) setQInput(patch.q);
    update({ tab: undefined, ...patch });
  };
  const openReview = (who: 'me' | 'all') => update({ tab: 'review', assignee: who === 'me' ? 'me' : undefined });

  // Tab counts come from data the page already loads (never hard-coded); omitted until that data is available.
  const groups = groupsQ.data;
  const marks = marksQ.data;
  const tabLink = (t: 'groups' | 'review', label: string, count?: number) => {
    const next = new URLSearchParams(sp);
    next.delete('page');
    if (t === 'review') next.set('tab', 'review'); else next.delete('tab');
    return (
      <Link to={`/fix-center?${next.toString()}`} aria-current={tab === t ? 'page' : undefined} className={`so-fix-tab${tab === t ? ' so-fix-tab--on' : ''}`}>
        {label}{count !== undefined ? ` (${count})` : ''}
      </Link>
    );
  };

  const tabs = (
    <nav aria-label="Fix Center views" className="so-fix-tabs">
      {tabLink('groups', 'Fix Groups', groups?.totalCount)}
      {tabLink('review', 'Marked for Review', summaryQ.data?.markedForReview)}
    </nav>
  );
  const loadingText = <p className="so-text-muted" role="status" aria-busy="true">Loading…</p>;

  return (
    <div className="so-fixc-page">
      <div className="so-prob-crumbs">
        <House size={16} />
        <Breadcrumbs items={[{ label: 'Dashboard', to: DASHBOARD_PATH }, { label: 'Monitoring' }, { label: FIX_COPY.nav }]} />
      </div>
      <PageHeader
        icon={<Wrench size={26} />}
        title={FIX_COPY.nav}
        description="Fix problems by what needs changing. Every suggestion is for you to review and apply in your own codebase."
      />

      {summaryQ.error != null && !summaryQ.data && (
        <Alert variant="error">{toErrorMessage(summaryQ.error)} <Button type="button" onClick={summaryQ.reload}>Retry</Button></Alert>
      )}
      {summaryQ.loading && !summaryQ.data && summaryQ.error == null && (
        <div className="so-fix-summary" role="status" aria-busy="true">
          <span className="visually-hidden">Loading summary…</span>
          {[0, 1, 2, 3].map((i) => <div key={i} className="so-skeleton so-fix-card so-fix-card--skeleton" aria-hidden="true" />)}
        </div>
      )}
      {summaryQ.data && <FixSummaryCards summary={summaryQ.data} onFilter={applyFilter} onReviewTab={openReview} />}

      {tab === 'groups' ? (
        <div className="so-fixc-layout">
          <aside className="so-fixc-aside">
            <Card>
              <FixGroupFilters
                values={values}
                options={options}
                qInput={qInput}
                onQ={setQInput}
                onChange={(patch) => update(patch as Record<string, string>)}
                onClear={clear}
              />
            </Card>
          </aside>
          <div className="so-fixc-results">
            <Card>
              {tabs}
              {groupsQ.error != null && (
                <Alert variant="error">{toErrorMessage(groupsQ.error)} <Button type="button" onClick={groupsQ.reload}>Retry</Button></Alert>
              )}
              {groupsQ.loading && !groups && loadingText}
              {groups && groups.items.length === 0 && (
                <div className="so-empty">
                  <div className="so-empty__title">{hasFilters ? FIX_COPY.emptyFilters : FIX_COPY.emptyGroups}</div>
                  {hasFilters && <Button type="button" onClick={clear}>Clear filters</Button>}
                </div>
              )}
              {groups && groups.items.length > 0 && (
                <>
                  <FixGroupList groups={groups.items} websiteId={values.websiteId} />
                  <FixPager noun="fix groups" page={groups.page} pageSize={groups.pageSize} totalCount={groups.totalCount} onPage={(p) => update({ page: String(p) }, true)}
                    pageSizes={FIX_PAGE_SIZES} onPageSize={(n) => update({ pageSize: String(n) })}
                  />
                </>
              )}
            </Card>
          </div>
        </div>
      ) : (
        <div className="so-fixc-results">
          <Card>
            {tabs}
            <div className="so-fix__actions so-fixc-marks-toolbar" role="group" aria-label="Show marks">
              <Button type="button" aria-pressed={assignee === 'me'} onClick={() => update({ assignee: 'me' })}>Assigned to me</Button>
              <Button type="button" aria-pressed={assignee === 'all'} onClick={() => update({ assignee: undefined })}>All</Button>
            </div>
            {marksQ.error != null && (
              <Alert variant="error">{toErrorMessage(marksQ.error)} <Button type="button" onClick={marksQ.reload}>Retry</Button></Alert>
            )}
            {marksQ.loading && !marks && loadingText}
            {marks && marks.items.length === 0 && (
              <div className="so-empty">
                <div className="so-empty__title">{FIX_COPY.emptyReview}</div>
              </div>
            )}
            {marks && marks.items.length > 0 && (
              <>
                <ReviewMarksTable items={marks.items} />
                <FixPager page={marks.page} pageSize={marks.pageSize} totalCount={marks.totalCount} onPage={(p) => update({ page: String(p) }, true)} />
              </>
            )}
          </Card>
        </div>
      )}
    </div>
  );
}
