import { useParams } from 'react-router-dom';
import { PublicPlaceholderPage } from '../../routes/PublicPlaceholderPage';
import { BLOG_POSTS, POPULAR_POSTS } from './blogContent';

/**
 * FE-BLOG-001: /blog/:slug. No article detail story or content exists yet, so a known slug shows the article title on
 * the shared "coming soon" page and an unknown slug says so (never an invented article body).
 */
export function BlogArticlePlaceholder() {
  const { slug } = useParams();
  const article = [...BLOG_POSTS, ...POPULAR_POSTS].find((p) => p.slug === slug);
  return <PublicPlaceholderPage title={article?.title ?? 'Article not found'} />;
}
