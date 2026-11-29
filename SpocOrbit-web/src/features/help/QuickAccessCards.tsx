import { QUICK_ACCESS } from './helpContent';
import { QuickAccessCard } from './QuickAccessCard';

/** FE-HELP-001 §3: Getting Started, User Guides, Video Tutorials, Contact Support (fixed order). */
export function QuickAccessCards() {
  return (
    <section className="so-help-section so-help-section--quick" aria-label="Quick access">
      <ul className="so-public-container so-help-quick-grid">
        {QUICK_ACCESS.map((item) => (
          <li key={item.title}><QuickAccessCard item={item} /></li>
        ))}
      </ul>
    </section>
  );
}
