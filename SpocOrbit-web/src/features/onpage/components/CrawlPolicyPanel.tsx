import { Check, CircleX, ShieldCheck } from '../../../components/icons';
import type { CrawlConfiguration } from '../../../types/crawl';
import { CrawlCard } from './CrawlCard';

interface Props {
  config: CrawlConfiguration | null;
  loading: boolean;
  error: string | null;
}

/** Labels and tooltips are static text; whether each rule is Active is the backend's flag, never assumed. */
const RULES: Array<{ key: keyof CrawlConfiguration['policy']; label: string; description: string }> = [
  { key: 'respectRobotsTxt', label: 'Respect robots.txt', description: 'URLs disallowed by robots.txt are skipped, not fetched.' },
  { key: 'blockPrivateNetworks', label: 'Block private & reserved IPs', description: 'Addresses in private and reserved ranges are never contacted.' },
  { key: 'preventSsrf', label: 'Prevent SSRF & DNS rebinding', description: 'Every redirect hop is checked and connections go only to validated addresses.' },
  { key: 'followRedirects', label: 'Follow redirects', description: 'Redirects are followed (up to a limit), each hop passing the same safety checks.' },
];

/** Informational: the backend does not allow editing these flags here. */
export function CrawlPolicyPanel({ config, loading, error }: Props) {
  return (
    <CrawlCard title="Crawl Policy & Safety" icon={ShieldCheck} loading={loading} error={error}>
      {config && (
        <ul className="so-crawl__policy">
          {RULES.map((r) => {
            const active = config.policy[r.key];
            return (
              <li key={r.key} title={r.description}>
                <span className={`so-crawl__policy-icon so-crawl__policy-icon--${active ? 'on' : 'off'}`} aria-hidden="true">
                  {active ? <Check size={14} strokeWidth={3} /> : <CircleX size={14} />}
                </span>
                <span>{r.label}<span className="visually-hidden">. {r.description}</span></span>
                <span className={`so-onpage__pill ${active ? 'so-onpage__pill--completed' : 'so-onpage__pill--cancelled'}`}>{active ? 'Active' : 'Inactive'}</span>
              </li>
            );
          })}
          <li><span className="so-crawl__policy-icon so-crawl__policy-icon--on" aria-hidden="true"><Check size={14} strokeWidth={3} /></span><span>Allowed domains</span><strong className="so-crawl__wrap">{config.allowedDomains.join(', ') || '—'}</strong></li>
          <li><span className="so-crawl__policy-icon so-crawl__policy-icon--on" aria-hidden="true"><Check size={14} strokeWidth={3} /></span><span>Rule-set version</span><strong>{config.ruleSetVersion}</strong></li>
        </ul>
      )}
    </CrawlCard>
  );
}
