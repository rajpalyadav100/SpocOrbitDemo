import { Folder } from '../../components/icons';
import { BLOG_CATEGORIES } from './blogContent';
import type { BlogCategoryFilter } from './blogTypes';

/** FE-BLOG-001 §8: Categories card with counts; shares the selected category with CategoryNav. */
export function CategorySidebar({ active, counts, onSelect }: {
  active: BlogCategoryFilter;
  counts: Record<BlogCategoryFilter, number>;
  onSelect: (c: BlogCategoryFilter) => void;
}) {
  return (
    <section className="so-blog-widget" aria-labelledby="so-blog-categories-title">
      <h2 id="so-blog-categories-title" className="so-blog-widget__title">
        <Folder size={22} /> Categories
      </h2>
      <ul className="so-blog-catlist">
        {BLOG_CATEGORIES.map(({ key, label, icon: Icon }) => (
          <li key={key}>
            <button
              type="button"
              className={`so-blog-catlist__btn${key === active ? ' is-active' : ''}`}
              aria-pressed={key === active}
              onClick={() => onSelect(key)}
            >
              <Icon size={16} />
              <span className="so-blog-catlist__label">{label}</span>
              <span className="so-blog-catlist__count">({counts[key]})</span>
            </button>
          </li>
        ))}
      </ul>
    </section>
  );
}
