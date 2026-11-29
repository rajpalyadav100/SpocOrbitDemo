import { useEffect, useRef } from 'react';
import type { MouseEvent } from 'react';

export interface OnThisPageItem {
  id: string;
  title: string;
}

/**
 * FE-LEGAL-001 §4: "On This Page" card. One DOM for every breakpoint: a sticky card on desktop, a sticky horizontally
 * scrollable chip strip below 992px (CSS only). The active item gets aria-current="location".
 */
export function OnThisPageNav({ items, activeId, onSelect }: { items: readonly OnThisPageItem[]; activeId: string; onSelect: (id: string) => void }) {
  const listRef = useRef<HTMLOListElement>(null);

  // Chip strip: keep the active chip in view without scrolling the page vertically.
  useEffect(() => {
    const list = listRef.current;
    const link = list?.querySelector<HTMLElement>('[aria-current="location"]');
    if (!list || !link || list.scrollWidth <= list.clientWidth) return;
    list.scrollTo?.({ left: Math.max(0, link.offsetLeft - 16), behavior: 'smooth' });
  }, [activeId]);

  const handleClick = (e: MouseEvent<HTMLAnchorElement>, id: string) => {
    e.preventDefault();
    onSelect(id);
  };

  return (
    <nav className="so-policy-nav" aria-labelledby="so-policy-nav-title">
      <h2 id="so-policy-nav-title" className="so-policy-nav__title">On This Page</h2>
      <ol ref={listRef} className="so-policy-nav__list">
        {items.map((item, i) => {
          const active = item.id === activeId;
          return (
            <li key={item.id}>
              <a
                href={`#${item.id}`}
                className={`so-policy-nav__link${active ? ' is-active' : ''}`}
                aria-current={active ? 'location' : undefined}
                onClick={(e) => handleClick(e, item.id)}
              >
                <span className="so-policy-nav__num">{i + 1}.</span> {item.title}
              </a>
            </li>
          );
        })}
      </ol>
    </nav>
  );
}
