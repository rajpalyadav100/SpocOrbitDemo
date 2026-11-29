import { useId } from 'react';
import { Calendar, ExternalLink, Mail, Phone, WhatsApp } from '../../components/icons';
import { CONTACT_CONFIG as C } from './contactConfig';
import { CONNECT } from './contactContent';
import { ContactChannelCard } from './ContactChannelCard';

/**
 * FE-CONTACT-001 §3: Let's Connect heading and the four channel cards in the approved order. Every destination comes
 * from contactConfig.ts; a channel without an approved value is not rendered (the demo button renders disabled).
 */
export function ConnectSection() {
  const demoNoteId = useId();
  return (
    <div className="so-contact-connect">
      <h2 id="so-contact-connect-title" className="so-contact-title">
        {CONNECT.titleLead}<span className="so-home-accent">{CONNECT.titleAccent}</span>
      </h2>
      <p className="so-contact-subtitle">{CONNECT.description}</p>
      <ul className="so-contact-connect__list" aria-labelledby="so-contact-connect-title">
        {C.email ? (
          <ContactChannelCard icon={Mail} title={CONNECT.email.title} description={CONNECT.email.description} copy={{ label: CONNECT.email.copyLabel, value: C.email }}>
            <a href={C.emailHref} className="so-contact-card__value">{C.email}</a>
          </ContactChannelCard>
        ) : null}
        {C.phone ? (
          <ContactChannelCard icon={Phone} title={CONNECT.phone.title} description={CONNECT.phone.description} copy={{ label: CONNECT.phone.copyLabel, value: C.phone }}>
            <a href={C.phoneHref} className="so-contact-card__value">{C.phone}</a>
          </ContactChannelCard>
        ) : null}
        {C.whatsapp ? (
          <ContactChannelCard icon={WhatsApp} title={CONNECT.whatsapp.title} description={CONNECT.whatsapp.description} copy={{ label: CONNECT.whatsapp.copyLabel, value: C.whatsapp }}>
            <a href={C.whatsappHref} target="_blank" rel="noopener noreferrer" className="so-contact-card__value">
              {C.whatsapp}
              <span className="visually-hidden"> on WhatsApp (opens in new tab)</span>
            </a>
          </ContactChannelCard>
        ) : null}
        <ContactChannelCard icon={Calendar} title={CONNECT.demo.title} description={CONNECT.demo.description}>
          {C.bookingUrl ? (
            <a href={C.bookingUrl} target="_blank" rel="noopener noreferrer" className="so-home-btn so-home-btn--outline so-contact-card__demo">
              {CONNECT.demo.cta} <ExternalLink size={16} />
              <span className="visually-hidden"> (opens in new tab)</span>
            </a>
          ) : (
            <>
              <button type="button" className="so-home-btn so-home-btn--outline so-contact-card__demo" disabled aria-describedby={demoNoteId}>
                {CONNECT.demo.cta} <ExternalLink size={16} />
              </button>
              <p id={demoNoteId} className="so-contact-card__note">{CONNECT.demo.unavailable}</p>
            </>
          )}
        </ContactChannelCard>
      </ul>
    </div>
  );
}
