import { useEffect, useState, type FormEvent } from 'react';
import { Search } from '../../components/icons';

/** FE-BLOG-001 §7: sidebar search. Filters on submit (Enter or the button), not on every keystroke. */
export function BlogSearch({ query, onSearch }: { query: string; onSearch: (q: string) => void }) {
  const [draft, setDraft] = useState(query);

  // Keep the field in step when the query changes elsewhere (e.g. "Show all posts").
  useEffect(() => setDraft(query), [query]);

  const submit = (e: FormEvent) => {
    e.preventDefault();
    onSearch(draft.trim());
  };

  return (
    <section className="so-blog-widget so-blog-widget--search" aria-label="Search the blog">
      <form role="search" className="so-blog-search" onSubmit={submit} noValidate>
        <label htmlFor="so-blog-search-input" className="visually-hidden">Search articles</label>
        <input
          id="so-blog-search-input"
          name="q"
          type="search"
          className="so-blog-search__input"
          placeholder="Search articles, guides..."
          value={draft}
          onChange={(e) => setDraft(e.target.value)}
        />
        <button type="submit" className="so-blog-search__btn" aria-label="Search">
          <Search size={20} />
        </button>
      </form>
    </section>
  );
}
