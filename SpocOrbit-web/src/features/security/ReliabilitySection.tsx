import { RELIABILITY, type ReliabilityItem } from './securityContent';

/** One centred reliability card: icon, large value/title, caption. */
function ReliabilityCard({ icon: Icon, value, label, metric = false }: ReliabilityItem) {
  return (
    <article className={`so-sec-reliability__card${metric ? ' so-sec-reliability__card--metric' : ''}`}>
      <span className="so-sec-reliability__icon" aria-hidden="true"><Icon size={40} strokeWidth={1.7} /></span>
      <h3 className="so-sec-reliability__value">{value}</h3>
      <p className="so-sec-reliability__label">{label}</p>
    </article>
  );
}

/**
 * FE-SEC-001 §7: "Uptime & Reliability" — heading, subtitle and four cards. The uptime figure is never a live metric:
 * it is the approved target from VITE_PUBLIC_UPTIME_SLA, or fallback wording when none is configured.
 */
export function ReliabilitySection() {
  const r = RELIABILITY;
  return (
    <section className="so-sec-reliability" aria-labelledby="so-sec-reliability-title">
      <div className="so-public-container">
        <h2 id="so-sec-reliability-title" className="so-sec-title">
          {r.titleLead} <span className="so-home-accent">{r.titleAccent}</span>
        </h2>
        <p className="so-sec-reliability__subtitle">{r.subtitle}</p>
        <ul className="so-sec-reliability__grid">
          {r.items.map((item) => (
            <li key={item.label}><ReliabilityCard {...item} /></li>
          ))}
        </ul>
      </div>
    </section>
  );
}
