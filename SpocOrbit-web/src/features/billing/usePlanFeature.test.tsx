import { describe, it, expect } from 'vitest';
import { render, screen } from '@testing-library/react';
import { Provider } from 'react-redux';
import { freePlan, planStore } from './planFixtures';
import { PAID_FEATURE, planFeatureEnabled, usePlanFeature } from './usePlanFeature';

// PLAN-FREE-001: paid third-party features are locked only when the loaded plan says they are off.

function Probe({ code }: { code: string }) {
  const { enabled, locked } = usePlanFeature(code);
  return <span>{`${String(enabled)}|${String(locked)}`}</span>;
}

describe('usePlanFeature (PLAN-FREE-001)', () => {
  it('reads a feature from the plan and treats a missing feature or plan as unknown', () => {
    const plan = freePlan({ [PAID_FEATURE.ai]: false, [PAID_FEATURE.email]: true });
    expect(planFeatureEnabled(plan, PAID_FEATURE.ai)).toBe(false);
    expect(planFeatureEnabled(plan, PAID_FEATURE.email)).toBe(true);
    expect(planFeatureEnabled(plan, PAID_FEATURE.performance)).toBeNull();
    expect(planFeatureEnabled(null, PAID_FEATURE.ai)).toBeNull();
  });

  it('locks a disabled feature, and never locks without a loaded plan or a store', () => {
    const { unmount } = render(<Provider store={planStore(freePlan())}><Probe code={PAID_FEATURE.performance} /></Provider>);
    expect(screen.getByText('false|true')).toBeInTheDocument();
    unmount();

    render(<Probe code={PAID_FEATURE.performance} />);
    expect(screen.getByText('null|false')).toBeInTheDocument();
  });
});
