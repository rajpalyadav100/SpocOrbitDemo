import { describe, expect, it } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { NewsletterForm } from './NewsletterForm';

// FE-BLOG-001 §10
describe('NewsletterForm', () => {
  it('validates the email, then reports the unavailable integration without showing success', async () => {
    render(<NewsletterForm />);
    const input = screen.getByRole('textbox', { name: 'Email address' });
    const button = screen.getByRole('button', { name: 'Subscribe' });

    fireEvent.click(button);
    expect(screen.getByText('Enter your email address.')).toBeInTheDocument();

    fireEvent.change(input, { target: { value: 'not-an-email' } });
    fireEvent.click(button);
    expect(screen.getByText('Enter a valid email address.')).toBeInTheDocument();
    expect(input).toHaveAttribute('aria-invalid', 'true');

    fireEvent.change(input, { target: { value: 'reader@example.com' } });
    fireEvent.click(button);
    expect(button).toBeDisabled();

    expect(await screen.findByText("Newsletter sign-up isn't available yet. Please check back soon.")).toBeInTheDocument();
    expect(button).toBeEnabled();
    expect(screen.queryByText(/Thanks for subscribing/)).not.toBeInTheDocument();
  });
});
