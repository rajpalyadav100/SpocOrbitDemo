import type { ReactNode } from 'react';
import { Copy, type IconComponent } from '../../components/icons';
import { showToast } from '../../components/Toast';
import { copyText } from '../fixes/lib/code';

interface Props {
  icon: IconComponent;
  title: string;
  description: string;
  /** The card's action: a mailto/tel/WhatsApp link or the demo button. */
  children: ReactNode;
  /** Value copied by the copy button; omit for cards without one. */
  copy?: { label: string; value: string };
}

/** FE-CONTACT-001 §3: one Let's Connect channel card (icon tile, title, description, action, optional copy button). */
export function ContactChannelCard({ icon: Icon, title, description, children, copy }: Props) {
  const onCopy = async () => {
    if (!copy) return;
    const result = await copyText(copy.value);
    if (result === 'copied') showToast(`${copy.label} copied.`, 4000, 'success');
    else showToast(`Could not copy the ${copy.label.toLowerCase()}. Please copy it manually.`, 6000, 'error');
  };

  return (
    <li className="so-contact-card">
      <span className="so-contact-card__icon" aria-hidden="true"><Icon size={28} strokeWidth={1.7} /></span>
      <div className="so-contact-card__body">
        <h3 className="so-contact-card__title">{title}</h3>
        <p className="so-contact-card__description">{description}</p>
        <div className="so-contact-card__action">{children}</div>
      </div>
      {copy ? (
        <button type="button" className="so-contact-card__copy" aria-label={`Copy ${copy.label.toLowerCase()}`} onClick={() => void onCopy()}>
          <Copy size={16} />
        </button>
      ) : null}
    </li>
  );
}
