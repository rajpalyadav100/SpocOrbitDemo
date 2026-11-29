import { ArrowDown, ArrowUp, Braces, FileText, Image, Info, Link2, Network, TriangleAlert, type IconComponent } from '../../../components/icons';
import { formatNumber } from '../lib';

export interface CrawlStatDelta {
  /** Change versus the previous completed audit, from backend history figures. */
  percent: number;
  /** Whether an increase is good news (pages) or bad news (errors). */
  upIsGood: boolean;
}

export interface CrawlStat {
  label: string;
  description: string;
  /** null = the backend could not provide it (shown as unavailable, never as 0). */
  value: number | null;
  /** Only set when the backend returned a previous value to compare with. */
  delta?: CrawlStatDelta | null;
}

interface Props {
  stats: CrawlStat[];
  loading: boolean;
}

const ICONS: Record<string, { icon: IconComponent; tone: string }> = {
  'Pages Discovered': { icon: FileText, tone: 'blue' },
  'Pages Fetched': { icon: Link2, tone: 'blue' }, // FE-CRAWL-LIMIT-001 (was "Pages Crawled")
  Errors: { icon: TriangleAlert, tone: 'red' },
  Warnings: { icon: TriangleAlert, tone: 'amber' },
  Info: { icon: Info, tone: 'blue' },
  // DG-ON-003: Page Facts cards
  'Pages Extracted': { icon: FileText, tone: 'blue' },
  'HTML Pages': { icon: Braces, tone: 'blue' },
  Images: { icon: Image, tone: 'blue' },
  Links: { icon: Link2, tone: 'blue' },
  'Structured Data': { icon: Network, tone: 'blue' },
};

function DeltaPill({ delta }: { delta: CrawlStatDelta }) {
  const rounded = Math.round(delta.percent);
  const flat = rounded === 0;
  const up = delta.percent > 0;
  const good = flat ? null : up === delta.upIsGood;
  const Arrow = up ? ArrowUp : ArrowDown;
  return (
    <span className={`so-crawl__delta so-crawl__delta--${flat ? 'flat' : good ? 'good' : 'bad'}`}>
      {!flat && <Arrow size={12} strokeWidth={3} />}
      {rounded > 0 ? '+' : ''}{rounded}%
      <span className="visually-hidden"> compared with the previous audit</span>
    </span>
  );
}

/** Five metric cards. A change pill shows only when the backend gave a previous value to compare with. */
export function CrawlStatCards({ stats, loading }: Props) {
  if (loading) return <div className="so-skeleton" role="status" aria-label="Loading crawl statistics" />;
  return (
    <ul className="so-onpage__metrics so-crawl__metrics" aria-label="Crawl statistics">
      {stats.map((s) => {
        const { icon: Icon, tone } = ICONS[s.label] ?? ICONS.Info;
        return (
          <li key={s.label} className="so-onpage__metric" title={s.description}>
            <div className="so-crawl__metric-main">
              <span className={`so-onpage__metric-icon so-onpage__metric-icon--${tone}`} aria-hidden="true"><Icon size={22} /></span>
              <span>
                <span className="so-onpage__metric-value">
                  {s.value === null ? <><span aria-hidden="true">—</span><span className="visually-hidden">Not available</span></> : formatNumber(s.value)}
                </span>
                <span className="so-onpage__metric-label">{s.label}</span>
                <span className="visually-hidden">{s.description}</span>
              </span>
            </div>
            <span className="so-crawl__delta-slot">{s.delta && <DeltaPill delta={s.delta} />}</span>
          </li>
        );
      })}
    </ul>
  );
}
