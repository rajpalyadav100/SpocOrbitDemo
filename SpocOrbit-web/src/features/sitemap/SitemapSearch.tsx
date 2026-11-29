import { useEffect, useState, type FormEvent } from 'react';
import { Search } from '../../components/icons';
import { SITEMAP_SEARCH as S } from './sitemapContent';

/** FE-SITEMAP-001 §5: page search (same pattern as HelpSearch). Enter and the Search button both submit the form. */
export function SitemapSearch({ query, onSearch }: { query: string; onSearch: (q: string) => void }) {
  const [draft, setDraft] = useState(query);

  // Keep the field in step when the query changes elsewhere (Clear search, back button).
  useEffect(() => setDraft(query), [query]);

  const submit = (e: FormEvent) => {
    e.preventDefault();
    onSearch(draft.trim());
  };

  return (
    <div className="so-public-container so-sitemap-search-wrap">
      <form role="search" aria-label={S.label} className="so-sitemap-search" onSubmit={submit} noValidate>
        <label htmlFor="so-sitemap-search-input" className="visually-hidden">{S.label}</label>
        <Search size={24} className="so-sitemap-search__icon" />
        <input
          id="so-sitemap-search-input"
          name="q"
          type="search"
          className="so-sitemap-search__input"
          placeholder={S.placeholder}
          value={draft}
          onChange={(e) => setDraft(e.target.value)}
        />
        <button type="submit" className="so-sitemap-search__btn">{S.button}</button>
      </form>
    </div>
  );
}
