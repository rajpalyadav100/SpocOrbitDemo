import { Link } from 'react-router-dom';
import { HELP_HERO as H, HELP_TOPICS } from './helpContent';
import { topicPath } from './helpLib';

/** FE-HELP-001 §2: Popular Topics chips. Each is a link to the matching category or topic filter on /help. */
export function PopularTopics() {
  return (
    <nav className="so-help-topics" aria-label="Popular topics">
      <span className="so-help-topics__label" aria-hidden="true">{H.topicsLabel}</span>
      <ul className="so-help-topics__list">
        {HELP_TOPICS.map((t) => (
          <li key={t.label}>
            <Link to={topicPath(t)} className="so-help-topics__chip">{t.label}</Link>
          </li>
        ))}
      </ul>
    </nav>
  );
}
