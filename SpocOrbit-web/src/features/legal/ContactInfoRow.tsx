import type { ContactItem } from './legalContent';

/** FE-LEGAL-001 §6.11 / FE-LEGAL-002 §6.13: email | phone | address row. An item without a destination renders as plain text. */
export function ContactInfoRow({ items, ariaLabel }: { items: readonly ContactItem[]; ariaLabel: string }) {
  return (
    <ul className="so-policy-contact" aria-label={ariaLabel}>
      {items.map(({ kind, label, href, icon: Icon, external }) => {
        if (!label) return null;
        const content = (
          <>
            <Icon size={20} className="so-policy-contact__icon" />
            <span>{label}</span>
          </>
        );
        return (
          <li key={kind} className="so-policy-contact__item">
            {!href ? (
              <span className="so-policy-contact__link">{content}</span>
            ) : external ? (
              <a href={href} target="_blank" rel="noopener noreferrer" className="so-policy-contact__link">
                {content}
                <span className="visually-hidden"> (opens in a new tab)</span>
              </a>
            ) : (
              <a href={href} className="so-policy-contact__link">{content}</a>
            )}
          </li>
        );
      })}
    </ul>
  );
}
