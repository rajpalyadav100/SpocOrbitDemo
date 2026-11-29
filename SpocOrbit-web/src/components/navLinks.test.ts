import { describe, expect, it } from 'vitest';
import { NAV_GROUPS } from './navLinks';

// DG-ON-001-FE: On-Page SEO is the first Monitoring item after Websites; the others keep their order.
describe('NAV_GROUPS', () => {
  it('lists Websites first under Monitoring (the starting point), then On-Page SEO, and keeps the other items in order', () => {
    const monitoring = NAV_GROUPS.find((g) => g.label === 'Monitoring');
    expect(monitoring?.items[0]).toMatchObject({ to: '/websites', label: 'Websites' });
    expect(monitoring?.items.map((i) => i.label)).toEqual([
      'Websites',
      'On-Page SEO',
      'SEO issues',
      'Accessibility',
      'Problems',
      'Fix Center',
      'History',
      'Reports',
    ]);
  });

  // OFF-REMOVE-001: Off-Page SEO and its AI & Automation group (AI Growth Manager) were removed.
  it('has no Off-Page SEO entry and no AI & Automation group', () => {
    expect(NAV_GROUPS.map((g) => g.label)).toEqual(['Overview', 'Monitoring', 'Account']);
    expect(NAV_GROUPS.flatMap((g) => g.items).filter((i) => i.to.startsWith('/off-page-seo'))).toEqual([]);
  });
});
