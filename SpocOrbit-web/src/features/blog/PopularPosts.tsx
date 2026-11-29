import { Link } from 'react-router-dom';
import { Flame } from '../../components/icons';
import { AboutImage } from '../about/AboutImage';
import { POPULAR_POSTS } from './blogContent';
import { articlePath, formatPostDate } from './blogLib';

/** FE-BLOG-001 §9: three popular articles (thumbnail, title, date); each entry is one link. */
export function PopularPosts() {
  return (
    <section className="so-blog-widget" aria-labelledby="so-blog-popular-title">
      <h2 id="so-blog-popular-title" className="so-blog-widget__title">
        <Flame size={22} className="so-blog-widget__flame" /> Popular Posts
      </h2>
      <ul className="so-blog-popular">
        {POPULAR_POSTS.map((p) => (
          <li key={p.slug} className="so-blog-popular__item so-blog-linkcard">
            <div className="so-blog-popular__thumb">
              <AboutImage {...p.image} alt="" className="so-blog-popular__img" />
            </div>
            <div>
              <Link to={articlePath(p.slug)} className="so-blog-popular__title so-blog-linkcard__link">{p.title}</Link>
              <time className="so-blog-popular__date" dateTime={p.date}>{formatPostDate(p.date)}</time>
            </div>
          </li>
        ))}
      </ul>
    </section>
  );
}
