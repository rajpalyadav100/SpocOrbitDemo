import type { IconComponent } from './icons';
import { LayoutDashboard, Globe, TriangleAlert, CreditCard, User, Search, SearchCheck, Accessibility, History, FileText, Mail, Check, KeyRound } from './icons';
import { DASHBOARD_PATH } from '../routes/paths';

export interface NavItem {
  to: string;
  label: string;
  icon: IconComponent;
  end?: boolean;
  /** DG-PROB-001: show the New + Regressed problem count next to the label. */
  badge?: 'problems' | 'fixes';
}

export interface NavGroup {
  label: string;
  items: NavItem[];
}

/**
 * Grouped navigation (category menu). Each group is a collapsible section;
 * feature tickets add items or new categories here. Items in Monitoring run top to bottom in the
 * order a new user works: add a site, scan it, fix what is found, track progress.
 */
export const NAV_GROUPS: NavGroup[] = [
  {
    label: 'Overview',
    items: [{ to: DASHBOARD_PATH, label: 'Dashboard', icon: LayoutDashboard, end: true }],
  },
  {
    label: 'Monitoring',
    items: [
      // Websites comes first: adding a site is the starting point for every other Monitoring screen.
      { to: '/websites', label: 'Websites', icon: Globe },
      { to: '/on-page-seo', label: 'On-Page SEO', icon: SearchCheck },
      { to: '/seo', label: 'SEO issues', icon: Search },
      { to: '/accessibility', label: 'Accessibility', icon: Accessibility },
      { to: '/problems', label: 'Problems', icon: TriangleAlert, badge: 'problems' },
      { to: '/fix-center', label: 'Fix Center', icon: Check, badge: 'fixes' },
      { to: '/history', label: 'History', icon: History },
      { to: '/reports', label: 'Reports', icon: FileText },
    ],
  },
  {
    label: 'Account',
    items: [
      { to: '/settings/members', label: 'Members', icon: User },
      { to: '/settings/notifications', label: 'Notifications', icon: Mail },
      { to: '/billing', label: 'Billing', icon: CreditCard },
      // UTH-001: in-app password change (also reachable from the user menu).
      { to: '/settings/password', label: 'Change password', icon: KeyRound },
    ],
  },
];
