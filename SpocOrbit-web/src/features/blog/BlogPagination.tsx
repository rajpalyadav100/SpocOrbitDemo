import { ChevronLeft, ChevronRight } from '../../components/icons';

/** FE-BLOG-001 §11: previous / page numbers / next. Only pages that exist are shown. */
export function BlogPagination({ page, totalPages, onChange }: { page: number; totalPages: number; onChange: (p: number) => void }) {
  const pages = Array.from({ length: totalPages }, (_, i) => i + 1);
  return (
    <nav className="so-pagination so-blog-pagination" aria-label="Blog pagination">
      <button type="button" className="so-blog-pagination__btn so-blog-pagination__arrow" aria-label="Previous page" disabled={page <= 1} onClick={() => onChange(page - 1)}>
        <ChevronLeft size={18} />
      </button>
      {pages.map((n) => (
        <button
          key={n}
          type="button"
          className={`so-blog-pagination__btn${n === page ? ' is-active' : ''}`}
          aria-label={`Page ${n}`}
          aria-current={n === page ? 'page' : undefined}
          onClick={() => n !== page && onChange(n)}
        >
          {n}
        </button>
      ))}
      <button type="button" className="so-blog-pagination__btn so-blog-pagination__arrow" aria-label="Next page" disabled={page >= totalPages} onClick={() => onChange(page + 1)}>
        <ChevronRight size={18} />
      </button>
    </nav>
  );
}
