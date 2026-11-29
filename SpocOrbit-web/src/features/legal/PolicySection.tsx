import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Check } from '../../components/icons';
import { ContactInfoRow } from './ContactInfoRow';
import type { ContactItem, PolicyBullet, PolicyLink, PolicySectionContent } from './legalContent';

const escapeRegExp = (v: string): string => v.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

/** FE-LEGAL-002: the section text with each `links` phrase rendered as a router link; the wording is unchanged. */
function renderIntro(intro: string, links?: PolicyLink[]): ReactNode {
  if (!links?.length) return intro;
  const byText = new Map(links.map((l) => [l.text, l.to]));
  const pattern = new RegExp(`(${links.map((l) => escapeRegExp(l.text)).join('|')})`);
  return intro.split(pattern).map((part, i) => {
    const to = byText.get(part);
    return to ? <Link key={i} to={to} className="so-policy-card__link">{part}</Link> : part;
  });
}

const bulletKey = (b: string | PolicyBullet): string => (typeof b === 'string' ? b : b.lead);

/**
 * FE-LEGAL-001 §6 / FE-LEGAL-002 §6 / FE-LEGAL-003 §6: one numbered policy card (icon tile, title, text, optional ticked
 * list, custom content such as provider cards, closing paragraph, contact row). FE-LEGAL-004: bullet phrases may link.
 */
export function PolicySection({ number, section: s, contactItems, contactLabel, children }: {
  number: number;
  section: PolicySectionContent;
  /** Shown when the section has `contact: true`. */
  contactItems?: readonly ContactItem[];
  contactLabel?: string;
  /** FE-LEGAL-003: custom content rendered after the bullets and before `afterText`. */
  children?: ReactNode;
}) {
  const Icon = s.icon;
  const titleId = `${s.id}-title`;
  return (
    <section id={s.id} className="so-policy-card" aria-labelledby={titleId}>
      <span className="so-policy-card__icon" aria-hidden="true"><Icon size={34} /></span>
      <div className="so-policy-card__body">
        {/* tabIndex -1: the nav moves focus here after scrolling. */}
        <h2 id={titleId} className="so-policy-card__title" tabIndex={-1}>{number}. {s.title}</h2>
        <p className="so-policy-card__text">{renderIntro(s.intro, s.links)}</p>
        {s.bullets && (
          <ul className="so-policy-card__list">
            {s.bullets.map((b) => (
              <li key={bulletKey(b)}>
                <span className="so-policy-card__tick" aria-hidden="true"><Check size={11} strokeWidth={3.4} /></span>
                {typeof b === 'string' ? renderIntro(b, s.bulletLinks) : <span><strong className="so-policy-card__lead">{b.lead}</strong> {b.text}</span>}
              </li>
            ))}
          </ul>
        )}
        {children}
        {s.afterText && <p className="so-policy-card__text so-policy-card__after">{s.afterText}</p>}
        {s.contact && contactItems && <ContactInfoRow items={contactItems} ariaLabel={contactLabel ?? 'Contact details'} />}
      </div>
    </section>
  );
}
