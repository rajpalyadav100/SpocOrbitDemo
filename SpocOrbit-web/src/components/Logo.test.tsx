import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { Logo } from './Logo';

describe('Logo', () => {
  it('exposes the accessible name "SpocOrbit"', () => {
    render(<Logo />);
    expect(screen.getByRole('img', { name: 'SpocOrbit' })).toBeInTheDocument();
  });
});
