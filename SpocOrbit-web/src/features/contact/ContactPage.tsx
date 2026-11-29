import { useCallback, useState } from 'react';
import { ToastRegion } from '../../components/Toast';
import { FaqAccordion } from '../pricing/FaqAccordion';
import type { ContactSubject } from '../../types/contact';
import { CONTACT_FAQ, EXPERT_SUBJECT } from './contactContent';
import { ContactHero } from './ContactHero';
import { ConnectSection } from './ConnectSection';
import { ContactForm } from './ContactForm';
import { OfficeSection } from './OfficeSection';
import { OfficeMap } from './OfficeMap';
import { ContactCta } from './ContactCta';

/**
 * FE-CONTACT-001: public Contact Us page (/contact), rendered inside PublicLayout (shared header and footer), in the
 * approved reference's section order. The only API call is the message form (api/contactApi.ts).
 */
export function ContactPage() {
  const [preset, setPreset] = useState<{ subject: ContactSubject; nonce: number }>();

  /** Talk to an Expert: the sales contact flow is the message form with Sales & Pricing preselected. */
  const talkToExpert = useCallback(() => {
    document.getElementById('contact-form')?.scrollIntoView?.({ behavior: 'smooth', block: 'start' });
    setPreset((p) => ({ subject: EXPERT_SUBJECT, nonce: (p?.nonce ?? 0) + 1 }));
  }, []);

  return (
    <div className="so-home so-mkt so-contact">
      <ToastRegion />
      <ContactHero />

      <section className="so-home-section so-contact-section" aria-label="Contact channels and message form">
        <div className="so-public-container so-contact-row so-contact-row--top">
          <ConnectSection />
          <ContactForm preset={preset} />
        </div>
      </section>

      <OfficeSection />

      <section className="so-home-section so-contact-section so-contact-faq" aria-labelledby="so-contact-faq-title">
        <div className="so-public-container so-contact-row so-contact-row--top">
          <div>
            <h2 id="so-contact-faq-title" className="so-contact-title so-contact-title--sm">
              {CONTACT_FAQ.titleLead}<span className="so-home-accent">{CONTACT_FAQ.titleAccent}</span>
            </h2>
            <p className="so-contact-subtitle">{CONTACT_FAQ.description}</p>
            <FaqAccordion items={CONTACT_FAQ.items} />
          </div>
          <OfficeMap />
        </div>
      </section>

      <ContactCta onTalkToExpert={talkToExpert} />
    </div>
  );
}
