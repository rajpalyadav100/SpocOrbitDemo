import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { ContactForm } from './ContactForm';

vi.mock('../../api/contactApi', () => ({ createContactMessage: vi.fn() }));
import { createContactMessage } from '../../api/contactApi';

const submit = () => fireEvent.click(screen.getByRole('button', { name: /Send Message|Sending/ }));
const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });

function fillValid() {
  type('Full Name', '  Asha Rao ');
  type('Email Address', 'asha@example.com');
  type('Subject', 'Partnership');
  type('Message', 'We would like to partner.');
}

// FE-CONTACT-001
describe('ContactForm', () => {
  beforeEach(() => vi.mocked(createContactMessage).mockReset());

  it('shows required-field errors, focuses the first invalid field and does not submit', () => {
    render(<ContactForm />);
    submit();

    expect(screen.getByText('Please enter your full name.')).toBeInTheDocument();
    expect(screen.getByText('Please enter your email address.')).toBeInTheDocument();
    expect(screen.getByText('Please select a subject.')).toBeInTheDocument();
    expect(screen.getByText('Please enter your message.')).toBeInTheDocument();
    expect(screen.getByLabelText('Full Name')).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByLabelText('Full Name')).toHaveFocus();
    expect(createContactMessage).not.toHaveBeenCalled();
  });

  it('rejects an invalid email and an invalid optional phone number', () => {
    render(<ContactForm />);
    fillValid();
    type('Email Address', 'asha@');
    type('Phone Number', 'call me');
    submit();

    expect(screen.getByText('Please enter a valid email address.')).toBeInTheDocument();
    expect(screen.getByText('Please enter a valid phone number.')).toBeInTheDocument();
    expect(createContactMessage).not.toHaveBeenCalled();
  });

  it('submits once while loading, then shows success and clears the form', async () => {
    let resolve!: (v: { id: string }) => void;
    vi.mocked(createContactMessage).mockReturnValueOnce(new Promise((r) => (resolve = r)));
    render(<ContactForm />);
    fillValid();

    submit();
    const button = screen.getByRole('button', { name: /Sending…/ });
    expect(button).toBeDisabled();
    submit();
    expect(createContactMessage).toHaveBeenCalledTimes(1);
    expect(createContactMessage).toHaveBeenCalledWith({
      fullName: 'Asha Rao',
      email: 'asha@example.com',
      phone: undefined,
      company: undefined,
      subject: 'Partnership',
      message: 'We would like to partner.',
    });

    resolve({ id: 'm1' });
    expect(await screen.findByText(/Your message has been sent/)).toBeInTheDocument();
    expect(screen.getByLabelText('Full Name')).toHaveValue('');
    expect(screen.getByLabelText('Message')).toHaveValue('');
  });

  it('shows the API error and keeps the entered values when submission fails', async () => {
    vi.mocked(createContactMessage).mockRejectedValueOnce(new Error('Network Error'));
    render(<ContactForm />);
    fillValid();
    submit();

    expect(await screen.findByRole('alert')).toHaveTextContent('Your message could not be sent. Network Error');
    expect(screen.getByLabelText('Full Name')).toHaveValue('  Asha Rao ');
    expect(screen.getByLabelText('Subject')).toHaveValue('Partnership');
    expect(screen.getByRole('button', { name: /Send Message/ })).toBeEnabled();
  });
});
