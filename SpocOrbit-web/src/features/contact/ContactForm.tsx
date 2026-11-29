import { useEffect, useRef, useState, type ChangeEvent, type FormEvent } from 'react';
import { Field } from '../../components/Field';
import { Alert } from '../../components/Alert';
import { ChevronDown, Send } from '../../components/icons';
import { createContactMessage } from '../../api/contactApi';
import { toErrorMessage } from '../../api/client';
import type { ContactSubject } from '../../types/contact';
import { focusFirstError, isEmail, isPhone, isValid, type Errors } from '../auth/validation';
import { CONTACT_CONFIG } from './contactConfig';
import { CONTACT_FORM as F, SUBJECTS } from './contactContent';

interface Values {
  fullName: string;
  email: string;
  phone: string;
  company: string;
  subject: ContactSubject | '';
  message: string;
}

const EMPTY: Values = { fullName: '', email: '', phone: '', company: '', subject: '', message: '' };
/** Display order, used to focus the first invalid field. */
const ORDER = ['fullName', 'email', 'phone', 'company', 'subject', 'message'];
const MAX = { fullName: 100, company: 150, message: 2000 };

function validate(v: Values): Errors {
  const errors: Errors = {};
  const fullName = v.fullName.trim();
  if (!fullName) errors.fullName = 'Please enter your full name.';
  else if (fullName.length > MAX.fullName) errors.fullName = `Full name must be ${MAX.fullName} characters or fewer.`;
  if (!v.email.trim()) errors.email = 'Please enter your email address.';
  else if (!isEmail(v.email)) errors.email = 'Please enter a valid email address.';
  if (v.phone.trim() && !isPhone(v.phone)) errors.phone = 'Please enter a valid phone number.';
  if (v.company.trim().length > MAX.company) errors.company = `Company name must be ${MAX.company} characters or fewer.`;
  if (!v.subject) errors.subject = 'Please select a subject.';
  const message = v.message.trim();
  if (!message) errors.message = 'Please enter your message.';
  else if (message.length > MAX.message) errors.message = `Message must be ${MAX.message} characters or fewer.`;
  return errors;
}

interface Props {
  /** Set by Talk to an Expert: preselects a subject and focuses the form (a new nonce re-applies it). */
  preset?: { subject: ContactSubject; nonce: number };
}

/**
 * FE-CONTACT-001 §4: Send Us a Message. Local state, validation on submit, single-flight submit to the contact API.
 * Success clears the form; failure keeps every value. No simulated success: the API result decides.
 */
export function ContactForm({ preset }: Props) {
  const [values, setValues] = useState<Values>(EMPTY);
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState('');
  const [sent, setSent] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const inFlight = useRef(false);

  useEffect(() => {
    if (!preset) return;
    setValues((v) => ({ ...v, subject: preset.subject }));
    setErrors((e) => {
      const next = { ...e };
      delete next.subject;
      return next;
    });
    document.getElementById('fullName')?.focus({ preventScroll: true });
  }, [preset]);

  const set = (key: keyof Values) => (e: ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) => {
    setValues((v) => ({ ...v, [key]: e.target.value }));
    setSent(false);
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (inFlight.current) return;
    setSent(false);
    setFormError('');
    const found = validate(values);
    setErrors(found);
    if (!isValid(found)) {
      focusFirstError(found, ORDER);
      return;
    }
    inFlight.current = true;
    setSubmitting(true);
    try {
      await createContactMessage({
        fullName: values.fullName.trim(),
        email: values.email.trim(),
        phone: values.phone.trim() || undefined,
        company: values.company.trim() || undefined,
        subject: values.subject as ContactSubject,
        message: values.message.trim(),
      });
      setValues(EMPTY);
      setSent(true);
    } catch (err) {
      const fallback = CONTACT_CONFIG.email ? ` You can also email us at ${CONTACT_CONFIG.email}.` : '';
      setFormError(`${F.failureLead} ${toErrorMessage(err)}${fallback}`);
    } finally {
      inFlight.current = false;
      setSubmitting(false);
    }
  };

  const described = (name: string) => (errors[name] ? `${name}-error` : undefined);

  return (
    <div id="contact-form" className="so-contact-form">
      <div className="so-contact-form__head">
        <span className="so-contact-form__icon" aria-hidden="true"><Send size={30} strokeWidth={1.7} /></span>
        <div>
          <h2 id="so-contact-form-title" className="so-contact-form__title">{F.title}</h2>
          <p className="so-contact-form__description">{F.description}</p>
        </div>
      </div>

      <form noValidate onSubmit={handleSubmit} aria-labelledby="so-contact-form-title" className="so-contact-form__grid">
        <div className="so-contact-form__cell so-contact-form__cell--required">
          <Field label={F.labels.fullName} name="fullName" value={values.fullName} placeholder={F.placeholders.fullName} required autoComplete="name" error={errors.fullName} disabled={submitting} onChange={set('fullName')} />
        </div>
        <div className="so-contact-form__cell so-contact-form__cell--required">
          <Field label={F.labels.email} name="email" type="email" value={values.email} placeholder={F.placeholders.email} required autoComplete="email" error={errors.email} disabled={submitting} onChange={set('email')} />
        </div>
        <div className="so-contact-form__cell">
          <Field label={F.labels.phone} name="phone" type="tel" value={values.phone} placeholder={F.placeholders.phone} autoComplete="tel" error={errors.phone} disabled={submitting} onChange={set('phone')} />
        </div>
        <div className="so-contact-form__cell">
          <Field label={F.labels.company} name="company" value={values.company} placeholder={F.placeholders.company} autoComplete="organization" error={errors.company} disabled={submitting} onChange={set('company')} />
        </div>

        <div className="so-contact-form__cell so-contact-form__cell--required so-contact-form__cell--full mb-3">
          <label htmlFor="subject" className="so-label d-block">{F.labels.subject}</label>
          <div className="so-contact-form__select">
            <select
              id="subject"
              name="subject"
              className={`so-field${errors.subject ? ' so-field--error' : ''}${values.subject ? '' : ' is-placeholder'}`}
              value={values.subject}
              required
              disabled={submitting}
              aria-invalid={errors.subject ? true : undefined}
              aria-describedby={described('subject')}
              onChange={set('subject')}
            >
              <option value="" disabled>{F.placeholders.subject}</option>
              {SUBJECTS.map((s) => <option key={s} value={s}>{s}</option>)}
            </select>
            <ChevronDown size={18} className="so-contact-form__chevron" />
          </div>
          {errors.subject ? <div id="subject-error" className="so-field-error">{errors.subject}</div> : null}
        </div>

        <div className="so-contact-form__cell so-contact-form__cell--required so-contact-form__cell--full mb-3">
          <label htmlFor="message" className="so-label d-block">{F.labels.message}</label>
          <textarea
            id="message"
            name="message"
            className={`so-field so-contact-form__textarea${errors.message ? ' so-field--error' : ''}`}
            value={values.message}
            placeholder={F.placeholders.message}
            rows={4}
            maxLength={MAX.message}
            required
            disabled={submitting}
            aria-invalid={errors.message ? true : undefined}
            aria-describedby={described('message')}
            onChange={set('message')}
          />
          {errors.message ? <div id="message-error" className="so-field-error">{errors.message}</div> : null}
        </div>

        {formError || sent ? (
          <div className="so-contact-form__cell--full">
            {formError ? <Alert variant="error">{formError}</Alert> : <Alert variant="success">{F.success}</Alert>}
          </div>
        ) : null}

        <div className="so-contact-form__cell--full">
          <button type="submit" className="so-home-btn so-home-btn--primary so-home-btn--block so-contact-form__submit" disabled={submitting} aria-busy={submitting || undefined}>
            <Send size={18} /> {submitting ? F.submitting : F.submit}
          </button>
        </div>
      </form>
    </div>
  );
}
