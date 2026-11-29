import { useSearchParams } from 'react-router-dom';
import { CASE_STUDIES, MORE_STORIES_ANCHOR, MORE_STORIES_HEADING as H } from './caseStudyContent';
import { filterCaseStudies, toCaseStudyFilter } from './caseStudyLib';
import type { CaseStudyFilterValue } from './caseStudyTypes';
import { CaseStudyFilters } from './CaseStudyFilters';
import { CaseStudyCard } from './CaseStudyCard';

const plural = (n: number): string => `${n} ${n === 1 ? 'case study' : 'case studies'}`;

/**
 * FE-CASE-001 §5–6: filters and the case study grid. The active filter lives in the URL (?category=, FE-BLOG-001
 * precedent) so the view can be shared and the back button works; All Case Studies is the default and is left out of the URL.
 */
export function MoreSuccessStories() {
  const [params, setParams] = useSearchParams();
  const active = toCaseStudyFilter(params.get('category'));
  const items = filterCaseStudies(CASE_STUDIES, active);

  const select = (f: CaseStudyFilterValue) => {
    const next = new URLSearchParams(params);
    if (f === 'all') next.delete('category');
    else next.set('category', f);
    setParams(next);
  };

  return (
    <section id={MORE_STORIES_ANCHOR} className="so-home-section so-case-section so-case-section--more" aria-labelledby="so-case-more-title">
      <div className="so-public-container">
        <h2 id="so-case-more-title" className="so-case-heading">
          {H.lead}<span className="so-home-accent">{H.accent}</span>
        </h2>
        <CaseStudyFilters active={active} onSelect={select} />
        <p className="visually-hidden" role="status">{`Showing ${plural(items.length)}`}</p>

        {items.length === 0 ? (
          <div className="so-empty so-case-empty">
            <p className="so-empty__title">No case studies in this category yet</p>
            <p className="so-text-muted">Explore our other customer success stories.</p>
            <button type="button" className="so-home-btn so-home-btn--outline so-home-btn--sm" onClick={() => select('all')}>
              Show all case studies
            </button>
          </div>
        ) : (
          <ul className="so-case-grid">
            {items.map((study) => (
              <li key={study.slug}><CaseStudyCard study={study} /></li>
            ))}
          </ul>
        )}
      </div>
    </section>
  );
}
