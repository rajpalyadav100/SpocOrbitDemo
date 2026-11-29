import { useEffect } from 'react';
import { Link } from 'react-router-dom';
import { useAppDispatch, useAppSelector } from '../../app/hooks';
import { fetchWebsites } from '../websites/websitesSlice';
import { PageHeader } from '../../components/PageHeader';
import { Card } from '../../components/Card';
import { A11yDisclaimer } from './components';
import { accessibilityPath } from './lib/filters';

/** DG-A11Y-001: entry point from the nav — pick a website; results live at /websites/:websiteId/accessibility. */
export function AccessibilityPage() {
  const dispatch = useAppDispatch();
  const websites = useAppSelector((s) => s.websites.items);

  useEffect(() => {
    void dispatch(fetchWebsites());
  }, [dispatch]);

  return (
    <>
      <PageHeader
        eyebrow="Monitoring"
        title="Accessibility"
        description="Choose a website to see its automated accessibility issues."
      />
      <A11yDisclaimer />
      <Card>
        {websites.length === 0 ? (
          <div className="so-empty">
            <div className="so-empty__title">No websites yet</div>
            <div className="so-text-muted">Add a website first, then run a crawl.</div>
            <Link to="/websites">Go to websites</Link>
          </div>
        ) : (
          <ul className="so-list">
            {websites.map((w) => (
              <li key={w.id}><Link to={accessibilityPath(w.id)}>{w.name}</Link></li>
            ))}
          </ul>
        )}
      </Card>
    </>
  );
}
