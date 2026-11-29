import { Link } from 'react-router-dom';
import { ArrowRight } from '../../components/icons';
import { AboutImage } from '../about/AboutImage';
import { MORE_STORIES_HEADING } from './caseStudyContent';
import { caseStudyPath } from './caseStudyLib';
import type { CaseStudy } from './caseStudyTypes';
import { CaseStudyMetric } from './CaseStudyMetric';

/**
 * FE-CASE-001 §6: grid card (image, category badge, title, two metrics, "Read Case Study" footer). The title link is
 * stretched over the whole card (FE-BLOG-001 `so-blog-linkcard`), so the card has one link named by its title; the
 * footer text is the visual CTA of that same link.
 */
export function CaseStudyCard({ study }: { study: CaseStudy }) {
  return (
    <article className="so-case-card so-blog-linkcard">
      <div className="so-case-card__media">
        <AboutImage {...study.image} className="so-case-card__img" />
      </div>
      <div className="so-case-card__body">
        <span className="so-case-badge">{study.industryLabel}</span>
        <h3 className="so-case-card__title">
          <Link to={caseStudyPath(study.slug)} className="so-blog-linkcard__link">{study.title}</Link>
        </h3>
        <ul className="so-case-card__metrics" aria-label={`${study.company} results`}>
          {study.metrics.map((m) => (
            <li key={m.label}><CaseStudyMetric metric={m} variant="inline" /></li>
          ))}
        </ul>
      </div>
      <div className="so-case-card__footer" aria-hidden="true">
        {MORE_STORIES_HEADING.cta} <ArrowRight size={18} />
      </div>
    </article>
  );
}
