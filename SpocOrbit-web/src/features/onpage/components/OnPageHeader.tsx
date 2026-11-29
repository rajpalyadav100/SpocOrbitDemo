import { useCallback, useEffect, useLayoutEffect, useRef, useState } from 'react';
import { NavLink, matchPath, useLocation } from 'react-router-dom';
import { Breadcrumbs, type Crumb } from '../../../components/Breadcrumbs';
import { PageHeader } from '../../../components/PageHeader';
import { Braces, ChevronDown, FileText, Gauge, GitCompare, History, House, Image, Layers, Lightbulb, Map as MapIcon, Settings, Tag, UploadCloud, type IconComponent } from '../../../components/icons';
import { AUDIT_MONITORING_PATH, CONTENT_QUALITY_PATH, CRAWL_DISCOVERY_PATH, KEYWORD_MAPPING_PATH, LINKS_IMAGES_PATH, METADATA_HEADINGS_PATH, ONPAGE_CMS_PATH, ONPAGE_PATH, ONPAGE_REPORTS_PATH, ONPAGE_SETTINGS_PATH, PAGE_FACTS_PATH, PERFORMANCE_PATH, RECOMMENDATIONS_PATH, SITEMAPS_PATH, STRUCTURED_DATA_PATH, TECHNICAL_SEO_PATH, visibleTabCount, withWebsite } from '../lib';

interface Props {
  websiteId?: string;
  /** DG-ON-002: page-specific heading (breadcrumb + title + description). Omit for the default On-Page SEO heading. */
  title?: string;
  description?: string;
  crumbs?: Crumb[];
}

interface OnPageTab {
  path: string;
  label: string;
  icon: IconComponent;
  /** Only the Overview tab matches its path exactly; the others also match their sub-pages. */
  end?: boolean;
}

/**
 * The module tabs in display order. DG-ON-004…016 added one tab each after the previous one; SEO Issues, Accessibility, Problems and Weekly
 * Reports are not repeated here because they are in the sidebar, and Crawl History opens from Crawl & Discovery.
 */
const TABS: readonly OnPageTab[] = [
  { path: ONPAGE_PATH, label: 'Overview', icon: House, end: true },
  { path: CRAWL_DISCOVERY_PATH, label: 'Crawl & Discovery', icon: History },
  { path: PAGE_FACTS_PATH, label: 'Page Facts', icon: Braces },
  { path: TECHNICAL_SEO_PATH, label: 'Technical SEO & Indexability', icon: Layers },
  { path: METADATA_HEADINGS_PATH, label: 'Metadata & Headings', icon: Tag },
  { path: CONTENT_QUALITY_PATH, label: 'Content Quality', icon: FileText },
  { path: LINKS_IMAGES_PATH, label: 'Links & Images', icon: Image },
  { path: SITEMAPS_PATH, label: 'Sitemaps', icon: MapIcon },
  { path: STRUCTURED_DATA_PATH, label: 'Structured Data', icon: Braces },
  { path: KEYWORD_MAPPING_PATH, label: 'Keyword Mapping', icon: Tag },
  { path: RECOMMENDATIONS_PATH, label: 'Recommendations', icon: Lightbulb },
  { path: PERFORMANCE_PATH, label: 'Page Performance', icon: Gauge },
  { path: AUDIT_MONITORING_PATH, label: 'Audit Monitoring', icon: GitCompare },
  { path: ONPAGE_REPORTS_PATH, label: 'Reports', icon: FileText },
  // DG-ON-015: always listed; the CMS pages show "not available" when the backend has it disabled.
  { path: ONPAGE_CMS_PATH, label: 'Website changes', icon: UploadCloud },
  { path: ONPAGE_SETTINGS_PATH, label: 'Settings', icon: Settings },
];

function TabContent({ tab }: { tab: OnPageTab }) {
  const Icon = tab.icon;
  return <><Icon size={16} />{tab.label}</>;
}

/**
 * Page title plus the module sub-navigation. Design gap 3: the design shows the tabs in one row, so the tabs that do not fit the width move
 * into a More menu (measured on resize). The More button is highlighted when the current page is one of its tabs.
 */
export function OnPageHeader({ websiteId, title, description, crumbs }: Props) {
  const { pathname } = useLocation();
  const navRef = useRef<HTMLElement>(null);
  const measureRef = useRef<HTMLDivElement>(null);
  const moreRef = useRef<HTMLDivElement>(null);
  const [visible, setVisible] = useState(TABS.length);
  const [open, setOpen] = useState(false);

  const activeIndex = TABS.findIndex((t) => matchPath({ path: t.path, end: !!t.end }, pathname));

  const measure = useCallback(() => {
    const nav = navRef.current;
    const box = measureRef.current;
    if (!nav || !box) return;
    const width = (el: Element | undefined) => (el ? el.getBoundingClientRect().width : 0);
    const items = Array.from(box.children);
    const widths = items.slice(0, TABS.length).map(width);
    const moreWidth = width(items[TABS.length]);
    const chevronWidth = width(items[TABS.length + 1]);
    let n = visibleTabCount(widths, nav.clientWidth, moreWidth);
    // When the current tab is in the menu, the button shows its label instead of "More", so it needs that much room.
    if (n < TABS.length && activeIndex >= n) n = visibleTabCount(widths, nav.clientWidth, widths[activeIndex] + chevronWidth + 8);
    setVisible(n);
  }, [activeIndex]);

  useLayoutEffect(() => {
    measure();
    if (typeof ResizeObserver === 'undefined' || !navRef.current) return undefined;
    const observer = new ResizeObserver(() => measure());
    observer.observe(navRef.current);
    return () => observer.disconnect();
  }, [measure]);

  // Close the menu on navigation, outside click and Escape.
  useEffect(() => setOpen(false), [pathname]);
  useEffect(() => {
    if (!open) return undefined;
    const onDown = (e: MouseEvent) => { if (!moreRef.current?.contains(e.target as Node)) setOpen(false); };
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') setOpen(false); };
    document.addEventListener('mousedown', onDown);
    document.addEventListener('keydown', onKey);
    return () => { document.removeEventListener('mousedown', onDown); document.removeEventListener('keydown', onKey); };
  }, [open]);

  const shown = TABS.slice(0, visible);
  const hidden = TABS.slice(visible);
  const hiddenActive = activeIndex >= visible ? TABS[activeIndex] : undefined;

  return (
    <>
      {crumbs && <Breadcrumbs items={crumbs} />}
      {/* DG-ON-003: default heading reads "Monitoring › On-Page SEO" above the title. */}
      {!crumbs && (
        <div className="so-pf__crumb">
          <span className="so-pill">Monitoring</span>
          <span aria-hidden="true" className="so-pf__crumb-sep">›</span>
          <span>On-Page SEO</span>
        </div>
      )}
      <PageHeader
        title={title ?? 'On-Page SEO'}
        description={description ?? "Crawl your website, find on-page SEO issues and improve your site's performance."}
      />
      <nav ref={navRef} className="so-onpage__nav" aria-label="On-Page SEO sections">
        {shown.map((tab) => (
          <NavLink key={tab.path} to={withWebsite(tab.path, websiteId)} end={tab.end}
            className={`so-onpage__tab${tab.end ? ' so-onpage__tab--home' : ''}`}>
            <TabContent tab={tab} />
          </NavLink>
        ))}
        {hidden.length > 0 && (
          <div ref={moreRef} className="so-onpage__more">
            <button type="button" className={`so-onpage__tab so-onpage__more-btn${hiddenActive ? ' active' : ''}`}
              aria-haspopup="true" aria-expanded={open} onClick={() => setOpen((o) => !o)}>
              {hiddenActive ? <TabContent tab={hiddenActive} /> : 'More'}<ChevronDown size={16} />
            </button>
            {open && (
              <ul className="so-onpage__menu" aria-label="More On-Page SEO sections">
                {hidden.map((tab) => (
                  <li key={tab.path}>
                    <NavLink to={withWebsite(tab.path, websiteId)} end={tab.end}><TabContent tab={tab} /></NavLink>
                  </li>
                ))}
              </ul>
            )}
          </div>
        )}
        {/* Off-screen copy used only to measure each tab's natural width (not focusable, hidden from assistive technology). */}
        <div ref={measureRef} className="so-onpage__measure" aria-hidden="true">
          {TABS.map((tab) => <span key={tab.path} className="so-onpage__tab"><TabContent tab={tab} /></span>)}
          <span className="so-onpage__tab">More<ChevronDown size={16} /></span>
          <span className="so-onpage__tab"><ChevronDown size={16} /></span>
        </div>
      </nav>
    </>
  );
}
