import { Link } from 'react-router-dom';
import { AboutImage } from '../about/AboutImage';
import { categoryLabel } from './blogContent';
import { articlePath } from './blogLib';
import type { BlogPost } from './blogTypes';
import { ArticleMeta } from './ArticleMeta';

/** FE-BLOG-001 §6: grid card (thumbnail, category badge, title, date, read time; "New" ribbon when flagged). Whole card is clickable. */
export function ArticleCard({ post }: { post: BlogPost }) {
  return (
    <article className="so-blog-card so-blog-linkcard">
      <div className="so-blog-card__media" style={{ aspectRatio: `${post.image.width} / ${post.image.height}` }}>
        <AboutImage {...post.image} className="so-blog-card__img" />
        {/* Sits exactly over the pill drawn in the approved artwork, so the label stays real text. */}
        {post.isNew && <span className="so-blog-card__new">New</span>}
      </div>
      <div className="so-blog-card__body">
        <span className="so-blog-badge">{categoryLabel(post.category)}</span>
        <h3 className="so-blog-card__title">
          <Link to={articlePath(post.slug)} className="so-blog-linkcard__link">{post.title}</Link>
        </h3>
        <ArticleMeta date={post.date} readMinutes={post.readMinutes} />
      </div>
    </article>
  );
}
