import { useState } from 'react';
import { NavLink } from 'react-router-dom';
import { X, ChevronDown } from './icons';
import { useAppDispatch, useAppSelector } from '../app/hooks';
import { useProblemAttentionCount } from '../features/problems/hooks';
import { useFixAssignedCount } from '../features/fixes/hooks';
import { closeSidebar } from '../features/ui/uiSlice';
import { Logo } from './Logo';
import { NAV_GROUPS } from './navLinks';

/** Plain, flat sidebar with collapsible category groups. Off-canvas drawer on mobile. */
export function SidebarNav() {
  const dispatch = useAppDispatch();
  const orgId = useAppSelector((s) => s.auth.user?.organizationId);
  const problemCount = useProblemAttentionCount(orgId);
  const fixCount = useFixAssignedCount(orgId);
  // All categories start expanded; users can collapse any of them.
  const [collapsed, setCollapsed] = useState<Record<string, boolean>>({});

  const toggle = (label: string) => setCollapsed((c) => ({ ...c, [label]: !c[label] }));

  return (
    <aside className="so-sidebar">
      <div className="so-sidebar__brand">
        <Logo height={40} />
        <button
          type="button"
          className="so-icon-btn so-sidebar__close"
          aria-label="Close navigation"
          onClick={() => dispatch(closeSidebar())}
        >
          <X />
        </button>
      </div>

      <nav className="so-sidebar__nav">
        {NAV_GROUPS.map((group) => {
          const isCollapsed = Boolean(collapsed[group.label]);
          return (
            <div
              key={group.label}
              className={`so-nav-group ${isCollapsed ? 'so-nav-group--collapsed' : ''}`.trim()}
            >
              <button
                type="button"
                className="so-nav-group__header"
                aria-expanded={!isCollapsed}
                onClick={() => toggle(group.label)}
              >
                <span>{group.label}</span>
                <ChevronDown className="so-nav-group__chevron" />
              </button>

              <div className="so-nav-group__items">
                {group.items.map(({ to, label, icon: Icon, end, badge }) => {
                  const count = badge === 'problems' ? problemCount : badge === 'fixes' ? fixCount : 0;
                  const badgeLabel = badge === 'fixes' ? `${count} fix${count === 1 ? '' : 'es'} assigned to you` : `${count} new or regressed`;
                  return (
                    <NavLink
                      key={to}
                      to={to}
                      end={end}
                      aria-label={count > 0 ? `${label}, ${badgeLabel}` : undefined}
                      className={({ isActive }) => `so-nav-item ${isActive ? 'so-nav-item--active' : ''}`.trim()}
                    >
                      <Icon />
                      <span>{label}</span>
                      {count > 0 && <span className="so-nav-badge" aria-hidden="true">{count > 99 ? '99+' : count}</span>}
                    </NavLink>
                  );
                })}
              </div>
            </div>
          );
        })}
      </nav>

      <div className="so-sidebar__footer">
        <span className="so-pill">Foundation build</span>
      </div>
    </aside>
  );
}
