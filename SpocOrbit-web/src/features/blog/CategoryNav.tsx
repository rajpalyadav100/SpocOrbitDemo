import { BLOG_CATEGORIES } from './blogContent';
import type { BlogCategoryFilter } from './blogTypes';

/** FE-BLOG-001 §3: horizontal category buttons below the hero (scrolls sideways on small screens). */
export function CategoryNav({ active, onSelect }: { active: BlogCategoryFilter; onSelect: (c: BlogCategoryFilter) => void }) {
  return (
    <nav className="so-blog-cats" aria-label="Blog categories">
      <div className="so-public-container">
        <ul className="so-blog-cats__list">
          {BLOG_CATEGORIES.map(({ key, label, icon: Icon }) => (
            <li key={key}>
              <button
                type="button"
                className={`so-blog-cats__btn${key === active ? ' is-active' : ''}`}
                aria-pressed={key === active}
                onClick={() => onSelect(key)}
              >
                <Icon size={18} />
                {label}
              </button>
            </li>
          ))}
        </ul>
      </div>
    </nav>
  );
}
