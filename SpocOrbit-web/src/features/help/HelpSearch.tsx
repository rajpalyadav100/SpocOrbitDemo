import { useEffect, useState, type FormEvent } from 'react';
import { Search } from '../../components/icons';
import { HELP_HERO as H } from './helpContent';

/** FE-HELP-001 §2: hero search. Enter and the Search button both submit the same form; filters on submit only. */
export function HelpSearch({ query, onSearch }: { query: string; onSearch: (q: string) => void }) {
  const [draft, setDraft] = useState(query);

  // Keep the field in step when the query changes elsewhere (Clear search, back button).
  useEffect(() => setDraft(query), [query]);

  const submit = (e: FormEvent) => {
    e.preventDefault();
    onSearch(draft.trim());
  };

  return (
    <form role="search" className="so-help-search" onSubmit={submit} noValidate>
      <label htmlFor="so-help-search-input" className="visually-hidden">Search the Help Center</label>
      <Search size={20} className="so-help-search__icon" />
      <input
        id="so-help-search-input"
        name="q"
        type="search"
        className="so-help-search__input"
        placeholder={H.searchPlaceholder}
        value={draft}
        onChange={(e) => setDraft(e.target.value)}
      />
      <button type="submit" className="so-help-search__btn">{H.searchButton}</button>
    </form>
  );
}
