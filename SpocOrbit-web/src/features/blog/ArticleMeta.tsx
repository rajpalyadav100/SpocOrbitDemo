import { useState } from 'react';
import { Calendar, Clock } from '../../components/icons';
import { formatPostDate, readTimeLabel } from './blogLib';
import type { BlogAuthor } from './blogTypes';

const initials = (name: string): string => name.split(/\s+/).map((w) => w[0] ?? '').join('').slice(0, 2).toUpperCase();

/** Approved author photo; initials until the file is supplied (no stand-in face). */
function AuthorAvatar({ author }: { author: BlogAuthor }) {
  const [failed, setFailed] = useState(false);
  if (failed || !author.avatar) {
    return <span className="so-blog-meta__avatar so-blog-meta__avatar--initials" aria-hidden="true">{initials(author.name)}</span>;
  }
  return <img className="so-blog-meta__avatar" src={author.avatar} alt="" width={32} height={32} loading="lazy" decoding="async" onError={() => setFailed(true)} />;
}

/**
 * FE-BLOG-001: article metadata. Grid cards show a calendar icon before the date; the featured card shows the author
 * (avatar + name) and separators instead, as in the reference.
 */
export function ArticleMeta({ date, readMinutes, author }: { date: string; readMinutes?: number; author?: BlogAuthor }) {
  return (
    <ul className={`so-blog-meta${author ? ' so-blog-meta--author' : ''}`}>
      {author && (
        <li className="so-blog-meta__item so-blog-meta__by">
          <AuthorAvatar author={author} />
          <span><span className="visually-hidden">By </span>{author.name}</span>
        </li>
      )}
      <li className="so-blog-meta__item">
        {!author && <Calendar size={15} />}
        <time dateTime={date}>{formatPostDate(date)}</time>
      </li>
      {readMinutes !== undefined && (
        <li className="so-blog-meta__item">
          <Clock size={15} />
          {readTimeLabel(readMinutes)}
        </li>
      )}
    </ul>
  );
}
