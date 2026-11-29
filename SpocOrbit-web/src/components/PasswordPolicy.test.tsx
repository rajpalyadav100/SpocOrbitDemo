import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { PasswordPolicy } from './PasswordPolicy';

const metFlags = () => screen.getAllByRole('listitem').map((li) => li.getAttribute('data-met'));

// UTH-001 (FE-11 / AC11): one indicator per backend rule, updated from the typed value.
describe('PasswordPolicy', () => {
  it('lists the five rules and marks each as met while typing', () => {
    const { rerender } = render(<PasswordPolicy id="policy" password="" />);

    expect(screen.getByText('Password must:')).toBeInTheDocument();
    expect(screen.getAllByRole('listitem')).toHaveLength(5);
    expect(metFlags()).toEqual(['false', 'false', 'false', 'false', 'false']);

    rerender(<PasswordPolicy id="policy" password="abc1" />);
    // order: length, upper, lower, number, special
    expect(metFlags()).toEqual(['false', 'false', 'true', 'true', 'false']);

    rerender(<PasswordPolicy id="policy" password="Abcdefg1!" />);
    expect(metFlags()).toEqual(['true', 'true', 'true', 'true', 'true']);
    expect(screen.getAllByText('(met)', { exact: false })).toHaveLength(5);
  });
});
