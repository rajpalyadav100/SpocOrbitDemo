import { useRef, useState, type FormEvent } from 'react';
import { Mail, Send } from '../../components/icons';
import { toErrorMessage } from '../../api/client';
import { isEmail } from '../auth/validation';
import { BLOG_NEWSLETTER as N } from './blogContent';
import { subscribeToNewsletter } from './blogLib';

type Status = 'idle' | 'submitting' | 'success' | 'error';

const validate = (email: string): string => {
  if (!email.trim()) return 'Enter your email address.';
  if (!isEmail(email)) return 'Enter a valid email address.';
  return '';
};

/**
 * FE-BLOG-001 §10: newsletter card. Validates the email, blocks duplicate submits while sending and reports the real
 * outcome. Success is shown only when subscribeToNewsletter resolves (it rejects until an integration exists).
 */
export function NewsletterForm() {
  const [email, setEmail] = useState('');
  const [error, setError] = useState('');
  const [status, setStatus] = useState<Status>('idle');
  const [message, setMessage] = useState('');
  const inputRef = useRef<HTMLInputElement>(null);

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (status === 'submitting') return;
    const fieldError = validate(email);
    setError(fieldError);
    setMessage('');
    if (fieldError) {
      setStatus('idle');
      inputRef.current?.focus();
      return;
    }
    setStatus('submitting');
    try {
      await subscribeToNewsletter(email.trim());
      setStatus('success');
      setMessage('Thanks for subscribing! Please check your inbox to confirm.');
      setEmail('');
    } catch (err) {
      setStatus('error');
      setMessage(toErrorMessage(err));
    }
  };

  const submitting = status === 'submitting';

  return (
    <section className="so-blog-widget so-blog-newsletter" aria-labelledby="so-blog-newsletter-title">
      <h2 id="so-blog-newsletter-title" className="so-blog-widget__title so-blog-newsletter__title">
        <Mail size={24} /> {N.title}
      </h2>
      <p className="so-blog-newsletter__description">{N.description}</p>
      <form className="so-blog-newsletter__form" onSubmit={onSubmit} noValidate aria-busy={submitting}>
        <label htmlFor="so-blog-newsletter-email" className="visually-hidden">Email address</label>
        <input
          ref={inputRef}
          id="so-blog-newsletter-email"
          name="newsletterEmail"
          type="email"
          autoComplete="email"
          className={`so-blog-newsletter__input${error ? ' is-invalid' : ''}`}
          placeholder={N.placeholder}
          value={email}
          disabled={submitting}
          aria-invalid={error ? true : undefined}
          aria-describedby={error ? 'so-blog-newsletter-error' : undefined}
          onChange={(e) => { setEmail(e.target.value); if (error) setError(''); }}
        />
        <button type="submit" className="so-blog-newsletter__btn" disabled={submitting} aria-label={submitting ? 'Subscribing…' : 'Subscribe'}>
          <Send size={20} />
        </button>
      </form>
      {error && <p id="so-blog-newsletter-error" className="so-blog-newsletter__error">{error}</p>}
      <p role="status" className={`so-blog-newsletter__status${status === 'error' ? ' is-error' : ''}${status === 'success' ? ' is-success' : ''}`}>
        {submitting ? 'Subscribing…' : message}
      </p>
    </section>
  );
}
