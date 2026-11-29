import { expect, test, type Page } from '@playwright/test';

// UTH-001 (AC17/AC18): password screens at mobile, tablet and desktop widths, API mocked.
const VIEWPORTS = [
  { name: 'mobile', width: 375, height: 812 },
  { name: 'tablet', width: 768, height: 1024 },
  { name: 'desktop', width: 1280, height: 800 },
];
const TOKEN = 'Q2hhbmdlTWVQbGVhc2VUaGlzSXNBVGVzdFRva2VuMTIz';

async function mockApi(page: Page) {
  await page.route('**/api/v1/**', async (route) => {
    const url = route.request().url();
    if (url.includes('/v1/auth/me')) return route.fulfill({ status: 401, json: { success: false } });
    if (url.includes('/v1/auth/reset-password/validate')) {
      return route.fulfill({ json: { success: true, payload: { status: 'valid' } } });
    }
    return route.fulfill({ json: { success: true, payload: null } });
  });
}

async function expectNoHorizontalScroll(page: Page) {
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
  expect(overflow).toBeLessThanOrEqual(0);
}

for (const vp of VIEWPORTS) {
  test(`password journeys fit and work by keyboard on ${vp.name}`, async ({ page }) => {
    await page.setViewportSize({ width: vp.width, height: vp.height });
    await mockApi(page);

    // Screen 1 → 2 → 3
    await page.goto('/login');
    await expectNoHorizontalScroll(page);
    await page.getByRole('link', { name: 'Forgot password?' }).click();
    await expect(page.getByRole('heading', { name: 'Forgot your password?' })).toBeVisible();
    await page.getByLabel('Email address').fill('ada@example.com');
    await page.keyboard.press('Enter');
    await expect(page.getByRole('heading', { name: 'Check your email' })).toBeVisible();
    await expectNoHorizontalScroll(page);

    // Screen 4 → 5 → 6, using the keyboard for the eye toggle
    await page.goto(`/reset-password?token=${TOKEN}`);
    // FE-AUTH-RP-001: public-layout Set a New Password page.
    await expect(page.getByRole('heading', { name: 'Create New Password' })).toBeVisible();
    await page.getByLabel('New Password', { exact: true }).fill('Abcdefg1!');
    await page.getByRole('button', { name: 'Show new password' }).focus();
    await page.keyboard.press('Space');
    await expect(page.getByLabel('New Password', { exact: true })).toHaveAttribute('type', 'text');
    await page.getByLabel('Confirm New Password', { exact: true }).fill('Abcdefg1!');
    await expectNoHorizontalScroll(page);
    await page.getByRole('button', { name: 'Update Password' }).click();
    await expect(page.getByRole('heading', { name: 'Password updated' })).toBeVisible();
    await expect(page).not.toHaveURL(/token=/);
  });
}
