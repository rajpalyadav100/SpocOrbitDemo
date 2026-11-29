import { useEffect, useState } from 'react';

/** Sticky public header (76px) plus breathing room; matches the section cards' scroll-margin-top. */
export const SECTION_SCROLL_OFFSET = 96;

/**
 * FE-LEGAL-001: scroll-spy for the On This Page nav. One IntersectionObserver watches the sections; the active id is
 * the first section intersecting the band below the sticky header. State changes only when the id changes (no per-frame
 * renders). Without IntersectionObserver (jsdom, old browsers) the initial id stays active.
 * `ids` must be a stable reference (a module constant).
 */
export function useActiveSection(ids: readonly string[], initialId?: string) {
  const [activeId, setActiveId] = useState<string>(() => (initialId && ids.includes(initialId) ? initialId : ids[0] ?? ''));

  useEffect(() => {
    if (typeof IntersectionObserver === 'undefined') return undefined;
    const visible = new Map<string, boolean>();
    const observer = new IntersectionObserver(
      (entries) => {
        entries.forEach((e) => visible.set(e.target.id, e.isIntersecting));
        const first = ids.find((id) => visible.get(id));
        if (first) setActiveId(first);
      },
      { rootMargin: `-${SECTION_SCROLL_OFFSET}px 0px -60% 0px` },
    );
    ids.forEach((id) => {
      const el = document.getElementById(id);
      if (el) observer.observe(el);
    });
    return () => observer.disconnect();
  }, [ids]);

  return [activeId, setActiveId] as const;
}
