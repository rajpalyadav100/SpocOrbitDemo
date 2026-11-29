import { expect, test, type Page } from '@playwright/test';

// FE-REN-001: no "Dev Growth" variant in page text, title, meta tags or manifest on main routes.
const OLD_NAME = /dev[ _-]?growth/i;

const USER = { userId: 'u1', email: 'a@b.co', displayName: 'Ada', organizationId: 'o1', roles: ['Owner'] };

async function mockApi(page: Page, signedIn: boolean) {
  await page.route('**/api/v1/**',async (route) => {
    const url = route.request().url();
    if (url.includes('/v1/auth/me')) {
      return signedIn
        ? route.fulfill({ json: { success: true, payload: USER } })
        : route.fulfill({ status: 401, json: { success: false } });
    }
    return route.fulfill({ json: { success: true, payload: null } });
  });
}

async function expectBranded(page: Page) {
  await expect(page).toHaveTitle(/ · SpocOrbit$/);
  const body = await page.locator('body').innerText();
  expect(body).not.toMatch(OLD_NAME);
  const metas = await page.locator('head meta').evaluateAll((els) => els.map((e) => e.getAttribute('content') ?? ''));
  for (const content of metas) expect(content).not.toMatch(OLD_NAME);
}

test('public routes are branded', async ({ page }) => {
  await mockApi(page, false);
  for (const path of ['/', '/login', '/register', '/forgot-password']) {
    await page.goto(path);
    await expect(page.getByRole('img', { name: 'SpocOrbit' }).first()).toBeVisible();
    await expectBranded(page);
  }
});

test('signed-in main routes are branded', async ({ page }) => {
  await mockApi(page, true);
  for (const path of ['/dashboard', '/websites', '/problems', '/fix-center', '/accessibility', '/settings/notifications', '/billing']) {
    await page.goto(path);
    await expect(page.getByRole('img', { name: 'SpocOrbit' }).first()).toBeVisible();
    await expectBranded(page);
  }
});

test('manifest and favicon have no old name and load', async ({ page, request }) => {
  await mockApi(page, false);
  await page.goto('/login');
  const manifest = await request.get('/manifest.webmanifest');
  expect(manifest.ok()).toBe(true);
  expect(await manifest.text()).not.toMatch(OLD_NAME);
  const icon = await request.get('/brand/favicon.svg');
  expect(icon.ok()).toBe(true);
});

// Real-browser axe run (jsdom cannot evaluate colour contrast). Covers the new wordmark.
test("axe finds no violations on the SpocOrbit wordmark", async ({ page }) => {
  const { readFileSync } = await import('node:fs');
  const axeSource = readFileSync(`${process.cwd()}/node_modules/axe-core/axe.min.js`, 'utf8');
  await mockApi(page, true);
  for (const path of ['/dashboard', '/problems', '/fix-center']) {
    await page.goto(path);
    await expect(page.getByRole('img', { name: 'SpocOrbit' }).first()).toBeVisible();
    await page.evaluate(axeSource);
    const violations = await page.evaluate(async () => {
      // @ts-expect-error axe is injected above
      const r = await window.axe.run(document, { resultTypes: ['violations'] });
      return r.violations.map((v: { id: string; nodes: { target: unknown }[] }) => `${v.id}: ${v.nodes.map((n) => String(n.target)).slice(0, 3).join(' | ')}`);
    });
    // Page-wide violations (landmarks, nav colours) pre-date FE-REN-001 and are reported, not asserted.
    console.log(path, 'pre-existing axe findings:', violations.filter((v) => !v.includes('so-logo')));
    expect(violations.filter((v) => v.includes('so-logo'))).toEqual([]);
  }
});
