import { useCallback, useEffect } from 'react';
import { useLocation } from 'react-router-dom';
import { useActiveSection } from './useActiveSection';

const prefersReducedMotion = (): boolean => window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false;

/**
 * FE-LEGAL-001 / FE-LEGAL-002: On This Page behaviour shared by the legal pages. Scroll-spy (useActiveSection), click
 * to a section (smooth scroll unless reduced motion, hash updated, focus on the heading), and the initial #id deep link.
 * `ids` must be a stable reference (a module constant).
 */
export function useSectionNav(ids: readonly string[]) {
  const { hash } = useLocation();
  const [activeId, setActiveId] = useActiveSection(ids, hash.slice(1));

  const goTo = useCallback(
    (id: string) => {
      const target = document.getElementById(id);
      if (!target) return;
      target.scrollIntoView?.({ behavior: prefersReducedMotion() ? 'auto' : 'smooth', block: 'start' });
      // Keep the router's history state; only the hash changes (shareable deep link).
      window.history.replaceState(window.history.state, '', `#${id}`);
      target.querySelector<HTMLElement>('h2')?.focus({ preventScroll: true });
      setActiveId(id);
    },
    [setActiveId],
  );

  // Deep link (e.g. /terms#governing-law): scroll once the sections exist.
  useEffect(() => {
    const id = hash.slice(1);
    if (ids.includes(id)) document.getElementById(id)?.scrollIntoView?.({ block: 'start' });
    // eslint-disable-next-line react-hooks/exhaustive-deps -- initial load only
  }, []);

  return { activeId, goTo };
}
