import { Link } from 'react-router-dom';
import { ArrowRight } from '../../components/icons';
import { AboutImage } from '../about/AboutImage';
import { HELP_FALLBACK_THUMB, TYPE_LABELS } from './helpContent';
import { helpArticlePath } from './helpLib';
import type { HelpArticle } from './helpTypes';

/** FE-HELP-001 §5: thumbnail, title, description, type pill and arrow; the whole row opens the article. */
export function FeaturedGuideRow({ article: a }: { article: HelpArticle }) {
  return (
    <Link to={helpArticlePath(a.slug)} className="so-help-guide">
      <span className="so-help-guide__thumb" aria-hidden="true">
        <AboutImage {...(a.thumbnail ?? HELP_FALLBACK_THUMB)} className="so-help-guide__img" />
      </span>
      <span className="so-help-guide__body">
        <h3 className="so-help-guide__title">{a.title}</h3>
        <span className="so-help-guide__description">{a.description}</span>
      </span>
      <span className="so-help-guide__meta">
        <span className={`so-help-guide__type so-help-guide__type--${a.type}`}>{TYPE_LABELS[a.type]}</span>
        <ArrowRight size={16} className="so-help-guide__arrow" />
      </span>
    </Link>
  );
}
