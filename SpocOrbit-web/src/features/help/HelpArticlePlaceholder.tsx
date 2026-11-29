import { useParams } from 'react-router-dom';
import { PublicPlaceholderPage } from '../../routes/PublicPlaceholderPage';
import { HELP_ARTICLES } from './helpContent';

/**
 * FE-HELP-001: /help/articles/:slug. No article detail story or content exists yet, so a known slug shows the article
 * title on the shared "coming soon" page and an unknown slug says so (never an invented article body).
 */
export function HelpArticlePlaceholder() {
  const { slug } = useParams();
  const article = HELP_ARTICLES.find((a) => a.slug === slug);
  return <PublicPlaceholderPage title={article?.title ?? 'Article not found'} />;
}
