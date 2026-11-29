import { CASE_STUDY_FILTERS } from './caseStudyContent';
import type { CaseStudyFilterValue } from './caseStudyTypes';

/**
 * FE-CASE-001 §5: industry filter buttons in the reference order (scroll sideways on small screens).
 * Reuses the FE-BLOG-001 category button styles (`so-blog-cats__*`).
 */
export function CaseStudyFilters({ active, onSelect }: { active: CaseStudyFilterValue; onSelect: (f: CaseStudyFilterValue) => void }) {
  return (
    <div className="so-blog-cats so-case-filters" role="group" aria-label="Filter case studies by industry">
      <ul className="so-blog-cats__list so-case-filters__list">
        {CASE_STUDY_FILTERS.map(({ key, label, icon: Icon }) => (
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
  );
}
