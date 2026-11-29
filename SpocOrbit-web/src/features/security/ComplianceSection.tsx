import { ComplianceCard } from './ComplianceCard';
import { COMPLIANCE } from './securityContent';

/** FE-SEC-001 §5: lavender panel — heading and description on the left, four standards separated by rules on the right. */
export function ComplianceSection() {
  const c = COMPLIANCE;
  return (
    <section className="so-sec-compliance" aria-labelledby="so-sec-compliance-title">
      <div className="so-public-container">
        <div className="so-sec-compliance__panel">
          <div className="so-sec-compliance__intro">
            <h2 id="so-sec-compliance-title" className="so-sec-title">
              {c.titleLead} <span className="so-home-accent">{c.titleAccent}</span>
            </h2>
            <p className="so-sec-compliance__description">{c.description}</p>
          </div>
          <ul className="so-sec-compliance__list">
            {c.items.map((item) => (
              <li key={item.name}><ComplianceCard {...item} /></li>
            ))}
          </ul>
        </div>
      </div>
    </section>
  );
}
