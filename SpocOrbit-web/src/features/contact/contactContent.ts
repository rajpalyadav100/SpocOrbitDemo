import type { FaqItem } from '../pricing/pricingContent';
import type { FinalCtaContent } from '../marketing/marketingTypes';
import type { ContactSubject } from '../../types/contact';

/**
 * FE-CONTACT-001: every word and asset path on the public Contact Us page (/contact), transcribed from the approved
 * reference. Business details (email, phone, address, URLs) live in contactConfig.ts. Images under
 * /marketing/contact/ are supplied by the business; FAQ answers and subject categories need approval before release
 * (see FE-CONTACT-001-NOTES.md).
 */

// ---------- Hero ----------
export const CONTACT_HERO = {
  label: 'Contact Us',
  titleLead: 'Get in Touch with',
  titleAccent: 'SpocOrbit',
  description: "Have a question, need support or want to explore a partnership? We're here to help.",
  trust: ['Quick Response', 'Expert Support', 'Business Friendly'],
  image: {
    /**
     * TEMPORARY: cut from the approved reference design (lavender backdrop, "How can we help you today?" bubble and
     * typing indicator included). Replace with the original export at 2x.
     */
    src: '/marketing/contact/hero-support.webp',
    alt: 'SpocOrbit customer support representative wearing a headset, working on a laptop showing the SpocOrbit logo',
    width: 635,
    height: 282,
  },
};

// ---------- Let's Connect ----------
export const CONNECT = {
  titleLead: "Let's ",
  titleAccent: 'Connect',
  description: 'Reach out to us through any of the following channels.',
  email: { title: 'Email Us', description: 'For general inquiries and support.', copyLabel: 'Email address' },
  phone: { title: 'Call Us', description: 'Mon – Sat, 10:00 AM – 7:00 PM (IST)', copyLabel: 'Phone number' },
  whatsapp: { title: 'Chat on WhatsApp', description: 'Get quick help and product information.', copyLabel: 'WhatsApp number' },
  demo: {
    title: 'Book a Demo',
    description: 'See SpocOrbit in action with our team.',
    cta: 'Schedule a Demo',
    unavailable: 'Online demo booking is coming soon. Send us a message with the subject Product Demo.',
  },
};

// ---------- Send Us a Message ----------
export const SUBJECTS: ContactSubject[] = [
  'General Inquiry',
  'Product Demo',
  'Sales & Pricing',
  'Technical Support',
  'Partnership',
  'Other',
];

/** Subject preselected by Talk to an Expert. */
export const EXPERT_SUBJECT: ContactSubject = 'Sales & Pricing';

export const CONTACT_FORM = {
  title: 'Send Us a Message',
  description: 'Tell us about your requirements and our team will get back to you shortly.',
  labels: {
    fullName: 'Full Name',
    email: 'Email Address',
    phone: 'Phone Number',
    company: 'Company Name',
    subject: 'Subject',
    message: 'Message',
  },
  placeholders: {
    fullName: 'Enter your name',
    email: 'Enter your email',
    phone: 'Enter phone number',
    company: 'Enter company name',
    subject: 'Select a subject',
    message: 'Type your message here...',
  },
  submit: 'Send Message',
  submitting: 'Sending…',
  success: 'Thank you! Your message has been sent. Our team will get back to you shortly.',
  failureLead: 'Your message could not be sent.',
};

// ---------- Office ----------
export const OFFICE = {
  title: 'Our Office',
  viewOnMap: 'View on Map',
  directions: 'Get Directions',
  visit: 'Visit Office',
  mapLinkLabel: 'View the SpocOrbit office location on Google Maps',
  image: {
    /** TEMPORARY: cut from the approved reference design. Replace with the original office photograph. */
    src: '/marketing/contact/office-building.webp',
    alt: 'The SpocOrbit office building in New Ashok Nagar, New Delhi',
    width: 426,
    height: 181,
  },
  map: {
    /** TEMPORARY: cut from the approved reference design, office marker and label included. */
    src: '/marketing/contact/office-map.webp',
    width: 478,
    height: 205,
    /** True while the image already shows the marker; set false with a plain map export so the HTML marker is drawn. */
    markerInImage: true,
  },
};

// ---------- FAQ ----------
export const CONTACT_FAQ = {
  titleLead: 'Frequently Asked ',
  titleAccent: 'Questions',
  description: 'Find quick answers to common queries.',
  items: [
    {
      question: 'How can I get a product demo?',
      answer: 'Use Book a Demo above, or send us a message with the subject Product Demo and our team will arrange a time that suits you.',
    },
    {
      question: 'What is the typical response time?',
      answer: 'Our team responds to messages, calls and WhatsApp chats during business hours, Mon – Sat, 10:00 AM – 7:00 PM (IST).',
    },
    {
      question: 'Do you offer support after purchase?',
      answer: 'Yes. Customers can reach our support team by email, phone or WhatsApp, or send a message with the subject Technical Support.',
    },
    {
      question: 'Can I discuss custom requirements?',
      answer: 'Yes. Send us a message describing your requirements, or book a demo, and our team will discuss the options with you.',
    },
  ] as FaqItem[],
};

// ---------- Final CTA ----------
export const CONTACT_CTA: FinalCtaContent = {
  title: 'Still Have Questions?',
  description: 'Our team is ready to help you choose the right plan and get started with SpocOrbit.',
  cta: 'Talk to an Expert',
};
