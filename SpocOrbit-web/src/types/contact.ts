/**
 * FE-CONTACT-001: public Contact Us form contract (anonymous POST /api/v1/contact).
 * The endpoint is a pending backend dependency (see FE-CONTACT-001-NOTES.md); keep this file in step with it.
 */

/** Inquiry categories shown in the Subject dropdown; sent as-is. */
export type ContactSubject =
  | 'General Inquiry'
  | 'Product Demo'
  | 'Sales & Pricing'
  | 'Technical Support'
  | 'Partnership'
  | 'Other';

export interface CreateContactMessageRequest {
  fullName: string;
  email: string;
  phone?: string;
  company?: string;
  subject: ContactSubject;
  message: string;
}

export interface ContactMessageReceipt {
  id: string;
}
