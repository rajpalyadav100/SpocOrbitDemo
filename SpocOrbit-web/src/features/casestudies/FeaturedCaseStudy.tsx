import { Link } from 'react-router-dom';
import { ArrowRight } from '../../components/icons';
import { AboutImage } from '../about/AboutImage';
import { FEATURED_CASE_STUDY as F, FEATURED_HEADING as H } from './caseStudyContent';
import { caseStudyPath } from './caseStudyLib';
import { CaseStudyMetric } from './CaseStudyMetric';

/**
 * FE-CASE-001 §4: large featured card. Image left, category badge, title and summary right, three metric cards
 * overlapping the image's bottom edge, and the designated "Read Full Case Study" CTA to the detail route.
 * Not affected by the category filters below it.
 */
export function FeaturedCaseStudy() {
  return (
    <section className="so-home-section so-case-section so-case-section--featured" aria-labelledby="so-case-featured-title">
      <div className="so-public-container">
        <h2 id="so-case-featured-title" className="so-case-heading">
          {H.lead}<span className="so-home-accent">{H.accent}</span>
        </h2>
        <article className="so-case-featured">
          <div className="so-case-featured__media">
            <AboutImage {...F.image} className="so-case-featured__img" />
          </div>
          <div className="so-case-featured__body">
            <span className="so-case-badge so-case-badge--solid">{F.industryLabel}</span>
            <h3 className="so-case-featured__title">{F.title}</h3>
            {F.summary && <p className="so-case-featured__summary">{F.summary}</p>}
          </div>
          <div className="so-case-featured__foot">
            <ul className="so-case-featured__metrics" aria-label={`${F.company} results`}>
              {F.metrics.map((m) => (
                <li key={m.label}><CaseStudyMetric metric={m} /></li>
              ))}
            </ul>
            <Link to={caseStudyPath(F.slug)} className="so-home-btn so-home-btn--outline so-home-btn--lg so-case-featured__cta">
              {H.cta}<span className="visually-hidden">: {F.title}</span> <ArrowRight size={18} />
            </Link>
          </div>
        </article>
      </div>
    </section>
  );
}
