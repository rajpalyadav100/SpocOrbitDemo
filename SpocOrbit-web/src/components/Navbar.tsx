import { useRef, useState, type FormEvent } from 'react';
import { Menu, Search, X } from './icons';
import { useAppDispatch } from '../app/hooks';
import { toggleSidebar } from '../features/ui/uiSlice';
import { UserMenu } from './UserMenu';
import { WorkspaceSelector } from './WorkspaceSelector';

/** Top navigation bar: menu toggle, search (inline on desktop, takeover on mobile), user menu. */
export function Navbar() {
  const dispatch = useAppDispatch();
  const [query, setQuery] = useState('');
  const [searchOpen, setSearchOpen] = useState(false);
  const mobileInput = useRef<HTMLInputElement>(null);

  const handleSearch = (e: FormEvent) => {
    e.preventDefault();
    // Global search is delivered in a later ticket; this is the entry point.
  };

  const openMobileSearch = () => {
    setSearchOpen(true);
    // Focus the field once it renders.
    requestAnimationFrame(() => mobileInput.current?.focus());
  };

  if (searchOpen) {
    return (
      <header className="so-navbar so-navbar--searching">
        <form className="so-search so-search--full" role="search" onSubmit={handleSearch}>
          <Search aria-hidden="true" />
          <input
            ref={mobileInput}
            type="search"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Search websites, problems…"
            aria-label="Search"
          />
        </form>
        <button type="button" className="so-icon-btn" aria-label="Close search" onClick={() => setSearchOpen(false)}>
          <X />
        </button>
      </header>
    );
  }

  return (
    <header className="so-navbar">
      <div className="so-navbar__left">
        <button
          type="button"
          className="so-icon-btn so-navbar__burger"
          aria-label="Open navigation"
          onClick={() => dispatch(toggleSidebar())}
        >
          <Menu />
        </button>

        <form className="so-search" role="search" onSubmit={handleSearch}>
          <Search aria-hidden="true" />
          <input
            type="search"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Search websites, problems…"
            aria-label="Search"
          />
        </form>
      </div>

      <div className="so-navbar__right">
        <button
          type="button"
          className="so-icon-btn so-navbar__searchbtn"
          aria-label="Search"
          onClick={openMobileSearch}
        >
          <Search />
        </button>
        <WorkspaceSelector />
        <UserMenu />
      </div>
    </header>
  );
}
