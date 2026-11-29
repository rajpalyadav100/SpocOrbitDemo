import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { VerificationStatusBadge } from './VerificationStatusBadge';

// AUTH-002 Screen 10: each state has its own text, not only a colour.
describe('VerificationStatusBadge', () => {
  it.each([
    ['verified', 'Verified'],
    ['pending', 'Pending Verification'],
    ['unverified', 'Unverified'],
  ] as const)('%s shows "%s"', (status, label) => {
    render(<VerificationStatusBadge status={status} />);
    expect(screen.getByText(label).parentElement).toHaveClass(`so-email-status--${status}`);
  });
});
