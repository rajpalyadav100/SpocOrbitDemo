import { describe, it, expect } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import type { RecPerformanceMetric } from '../../../types/recommendations';
import { PerformanceMetrics } from './PerformanceMetrics';

const metric = (over: Partial<RecPerformanceMetric>): RecPerformanceMetric => ({
  name: 'LCP', value: 2.4, unit: 's', source: 'PageSpeed', device: 'Mobile', measuredAt: '2026-11-12T09:24:00Z', kind: 'Lab', ...over,
});

describe('PerformanceMetrics (FE-ON-011.9)', () => {
  it('shows Lab and Field in separate labelled panels with source and device', () => {
    render(<PerformanceMetrics metrics={[metric({}), metric({ kind: 'Field', value: 3.1, source: 'CrUX', device: 'Desktop' })]} />);

    const lab = screen.getByRole('region', { name: 'Lab data' });
    const field = screen.getByRole('region', { name: 'Field data' });
    expect(within(lab).getByText('PageSpeed')).toBeTruthy();
    expect(within(lab).getByText('Mobile')).toBeTruthy();
    expect(within(field).getByText('CrUX')).toBeTruthy();
    expect(within(field).queryByText('PageSpeed')).toBeNull();
  });

  it('shows a missing value as Unavailable, never 0, and an empty class as unavailable', () => {
    render(<PerformanceMetrics metrics={[metric({ value: null, source: null })]} />);

    const lab = screen.getByRole('region', { name: 'Lab data' });
    expect(within(lab).getAllByText('Unavailable').length).toBeGreaterThanOrEqual(2);
    expect(within(lab).queryByText(/^0/)).toBeNull();
    expect(within(screen.getByRole('region', { name: 'Field data' })).getByText(/Unavailable: no field measurement/)).toBeTruthy();
  });
});
