import { describe, expect, it } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { Testimonials } from './Testimonials';

const firstName = () => screen.getAllByRole('listitem')[0].querySelector('.so-home-testimonial__name')?.textContent;

// FE-HOME-001 §8
describe('Testimonials', () => {
  it('rotates the cards with the next and previous buttons, wrapping around', () => {
    render(<Testimonials />);
    expect(firstName()).toBe('Amit Sharma');

    fireEvent.click(screen.getByRole('button', { name: 'Next testimonial' }));
    expect(firstName()).toBe('Priya Verma');
    expect(screen.getByText('Showing testimonial 2 of 3: Priya Verma')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Previous testimonial' }));
    fireEvent.click(screen.getByRole('button', { name: 'Previous testimonial' }));
    expect(firstName()).toBe('Rahul Mehta');
  });
});
