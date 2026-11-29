import { afterEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { OnPageHeader } from './OnPageHeader';
import { visibleTabCount } from '../lib';

// Design gap 3: the tabs stay in one row; the ones that do not fit move into a More menu.
describe('visibleTabCount', () => {
  it('keeps every tab when the row fits or the width is unknown', () => {
    expect(visibleTabCount([100, 100, 100], 348, 80, 24)).toBe(3); // 300 + 2 gaps
    expect(visibleTabCount([100, 100, 100], 0, 80, 24)).toBe(3);
  });

  it('leaves room for the More button when the row does not fit', () => {
    // 2 tabs (224) + gap (24) + More (80) = 328 fits in 340; a third tab would not.
    expect(visibleTabCount([100, 100, 100, 100], 340, 80, 24)).toBe(2);
  });

  it('always keeps at least one tab in the row', () => {
    expect(visibleTabCount([300, 300], 100, 80, 24)).toBe(1);
  });
});

describe('OnPageHeader tabs', () => {
  afterEach(() => vi.restoreAllMocks());

  function renderAt(path: string, { tabWidth, navWidth }: { tabWidth: number; navWidth: number }) {
    vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockReturnValue({ width: tabWidth } as DOMRect);
    vi.spyOn(HTMLElement.prototype, 'clientWidth', 'get').mockReturnValue(navWidth);
    return render(
      <MemoryRouter initialEntries={[path]}>
        <OnPageHeader websiteId="w1" />
      </MemoryRouter>,
    );
  }

  it('shows every tab and no More button when they all fit', () => {
    renderAt('/on-page-seo', { tabWidth: 0, navWidth: 0 });
    const nav = screen.getByRole('navigation', { name: 'On-Page SEO sections' });
    expect(within(nav).getAllByRole('link')).toHaveLength(16);
    expect(within(nav).queryByRole('button')).not.toBeInTheDocument();
  });

  it('moves the overflowing tabs into the More menu', () => {
    // 3 tabs of 100 + 2 gaps + gap + More (100) = 448 <= 500.
    renderAt('/on-page-seo/crawl-discovery', { tabWidth: 100, navWidth: 500 });
    const nav = screen.getByRole('navigation', { name: 'On-Page SEO sections' });
    expect(within(nav).getAllByRole('link').map((l) => l.textContent)).toEqual(['Overview', 'Crawl & Discovery', 'Page Facts']);

    const more = within(nav).getByRole('button', { name: 'More' });
    expect(more).toHaveAttribute('aria-expanded', 'false');
    fireEvent.click(more);
    const menu = within(nav).getByRole('list', { name: 'More On-Page SEO sections' });
    expect(within(menu).getAllByRole('link')).toHaveLength(13);
    expect(within(menu).getByRole('link', { name: 'Settings' })).toHaveAttribute('href', '/on-page-seo/settings?websiteId=w1');

    fireEvent.keyDown(document, { key: 'Escape' });
    expect(within(nav).queryByRole('list', { name: 'More On-Page SEO sections' })).not.toBeInTheDocument();
  });

  it('shows the current tab on the More button when it is in the menu', () => {
    renderAt('/on-page-seo/settings', { tabWidth: 100, navWidth: 500 });
    const nav = screen.getByRole('navigation', { name: 'On-Page SEO sections' });
    const more = within(nav).getByRole('button', { name: 'Settings' });
    expect(more).toHaveClass('active');
    // The longer button label leaves room for one tab fewer.
    expect(within(nav).getAllByRole('link')).toHaveLength(2);
  });
});
