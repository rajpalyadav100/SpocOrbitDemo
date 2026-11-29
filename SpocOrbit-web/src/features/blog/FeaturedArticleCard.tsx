import { Link } from 'react-router-dom';
import { ArrowRight } from '../../components/icons';
import { AboutImage } from '../about/AboutImage';
import { BLOG_AUTHOR } from './blogContent';
import { articlePath } from './blogLib';
import type { BlogPost } from './blogTypes';
import { ArticleMeta } from './ArticleMeta';

/**
 * FE-BLOG-001 §5: large featured card (image left, details right). The title link is stretched over the whole card, so
 * the card has a single link with the article title as its name; the round arrow is decorative.
 */
export function FeaturedArticleCard({ post }: { post: BlogPost }) {
  return (
    <article className="so-blog-featured so-blog-linkcard">
      <div className="so-blog-featured__media">
        <AboutImage {...post.image} className="so-blog-featured__img" priority />
      </div>
      <div className="so-blog-featured__body">
        <span className="so-blog-badge so-blog-badge--solid">Featured</span>
        <h3 className="so-blog-featured__title">
          <Link to={articlePath(post.slug)} className="so-blog-linkcard__link">{post.title}</Link>
        </h3>
        {post.excerpt && <p className="so-blog-featured__excerpt">{post.excerpt}</p>}
        <ArticleMeta date={post.date} readMinutes={post.readMinutes} author={BLOG_AUTHOR} />
        <span className="so-blog-featured__arrow" aria-hidden="true"><ArrowRight size={20} /></span>
      </div>
    </article>
  );
}
