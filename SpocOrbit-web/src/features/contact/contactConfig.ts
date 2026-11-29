/**
 * FE-CONTACT-001: approved business contact details for the public Contact Us page — the single source of truth for
 * every link, copy action and map destination on /contact. Values come from VITE_CONTACT_* when set, otherwise from the
 * approved reference design. An empty value hides the action (the booking button renders disabled) instead of guessing
 * a destination. See FE-CONTACT-001-NOTES.md for the values still awaiting business sign-off.
 */
const env = import.meta.env;

const digitsOnly = (v: string): string => v.replace(/\D/g, '');

const email = env.VITE_CONTACT_EMAIL ?? 'support@spocorbit.com';
const phone = env.VITE_CONTACT_PHONE ?? '+91 98765 43210';
const whatsapp = env.VITE_CONTACT_WHATSAPP ?? '+91 98765 43210';
/** No approved scheduling destination exists yet; never invent one. */
const bookingUrl = env.VITE_CONTACT_BOOKING_URL ?? '';

const companyName = 'SPOCDEV Technologies';
/** Address lines as displayed; the map and directions query is built from the same lines. */
const addressLines = ['New Ashok Nagar,', 'New Delhi – 110096, India'];
const mapQuery = encodeURIComponent(`${companyName}, New Ashok Nagar, New Delhi 110096, India`);

export const CONTACT_CONFIG = {
  email,
  emailHref: email ? `mailto:${email}` : '',
  phone,
  phoneHref: phone ? `tel:+${digitsOnly(phone)}` : '',
  whatsapp,
  whatsappHref: whatsapp ? `https://wa.me/${digitsOnly(whatsapp)}` : '',
  bookingUrl,
  companyName,
  addressLines,
  /** Short address on the map marker label. */
  mapLabel: 'New Ashok Nagar, New Delhi',
  mapUrl: `https://www.google.com/maps/search/?api=1&query=${mapQuery}`,
  directionsUrl: `https://www.google.com/maps/dir/?api=1&destination=${mapQuery}`,
};
