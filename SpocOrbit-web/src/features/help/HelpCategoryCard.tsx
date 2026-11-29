import { Link } from 'react-router-dom';
import { ArrowRight } from '../../components/icons';
import type { HelpCategory } from './helpTypes';
import { articlesLabel, categoryPath } from './helpLib';

/** FE-HELP-001 §4: one category card with its computed article count; the whole card opens the category listing. */
export function HelpCategoryCard({ category: { key, title, description, icon: Icon }, count }: { category: HelpCategory; count: number }) {
  return (
    <Link to={categoryPath(key)} className="so-help-cat">
      <Icon size={34} strokeWidth={1.6} className="so-help-cat__icon" />
      <h3 className="so-help-cat__title">{title}</h3>
      <p className="so-help-cat__description">{description}</p>
      <span className="so-help-cat__count">
        {articlesLabel(count)} <ArrowRight size={16} />
      </span>
    </Link>
  );
}
