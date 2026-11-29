import { useEffect } from 'react';
import { useLocation } from 'react-router-dom';
import { Puzzle } from '../../components/icons';
import { StatsStrip } from '../home/StatsStrip';
import { FeatureHero } from '../marketing/FeatureHero';
import { FeatureFinalCta } from '../marketing/FeatureFinalCta';
import { CtaGrowthArt } from '../marketing/CtaGrowthArt';
import { IntegrationsHeroArt } from './IntegrationsHeroArt';
import { PopularIntegrations } from './PopularIntegrations';
import { IntegrationSteps } from './IntegrationSteps';
import { INTEGRATION_BENEFITS, INTEGRATION_HIGHLIGHTS, INTEGRATIONS_CTA, INTEGRATIONS_HERO } from './integrationsContent';

/**
 * FE-INT-001: public Integrations page (/integrations), in the approved reference's section order. Rendered inside
 * PublicLayout (shared header and footer). Static content: no integration-status requests; Connect opens the existing
 * in-app connection flows (see IntegrationConnectCard).
 */
export function IntegrationsPage() {
  const { hash } = useLocation();

  // In-page anchor (#how-integrations-work, the demo fallback): the router changes the hash but does not scroll.
  useEffect(() => {
    if (!hash) return;
    document.getElementById(hash.slice(1))?.scrollIntoView?.({ behavior: 'smooth', block: 'start' });
  }, [hash]);

  const b = INTEGRATION_BENEFITS;
  return (
    <div className="so-home so-mkt so-int">
      <FeatureHero content={INTEGRATIONS_HERO} preview={<IntegrationsHeroArt />} />
      <StatsStrip items={INTEGRATION_HIGHLIGHTS} label="Integration highlights" className="so-mkt-benefits so-int-highlights" />
      <PopularIntegrations />
      <IntegrationSteps />
      <StatsStrip
        items={b.items}
        title={<>{b.titleLead} <span className="so-home-accent">{b.titleAccent}</span></>}
        titleId="so-int-benefits-title"
        className="so-mkt-benefits so-int-benefits"
      />
      <FeatureFinalCta content={INTEGRATIONS_CTA} icon={<Puzzle size={52} strokeWidth={1.6} />} art={<CtaGrowthArt />} />
    </div>
  );
}
