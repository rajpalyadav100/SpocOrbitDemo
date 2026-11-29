import { useEffect } from 'react';
import { Rocket } from '../components/icons';
import { FeatureFinalCta } from '../features/marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../features/marketing/CtaGrowthArt';
import { NotFoundHero } from '../features/notfound/NotFoundHero';
import { NotFoundCards } from '../features/notfound/NotFoundCards';
import { NOT_FOUND_CTA } from '../features/notfound/notFoundContent';

/**
 * FE-404-001: branded 404, the application-wide `*` fallback inside PublicLayout (shared header and footer).
 * The requested URL is kept (no redirect). A static SPA host answers 200, so the page asks search engines not to index it;
 * the real 404 status is a hosting rule (FE-404-001-NOTES.md).
 */
export function NotFoundPage() {
  useEffect(() => {
    const meta = document.createElement('meta');
    meta.name = 'robots';
    meta.content = 'noindex';
    document.head.appendChild(meta);
    return () => meta.remove();
  }, []);

  return (
    <div className="so-home so-mkt so-404">
      <NotFoundHero />
      <NotFoundCards />
      <FeatureFinalCta content={NOT_FOUND_CTA} icon={<Rocket size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}
