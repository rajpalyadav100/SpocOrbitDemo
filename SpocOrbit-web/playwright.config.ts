import { defineConfig } from '@playwright/test';

// FE-REN-001 text scan. Runs against a local Vite dev server with the API mocked in the spec;
// set E2E_BASE_URL to point it at staging instead.
const baseURL = process.env.E2E_BASE_URL ?? 'http://localhost:5173';

export default defineConfig({
  testDir: './e2e',
  use: { baseURL },
  webServer: process.env.E2E_BASE_URL
    ? undefined
    : { command: 'npm run dev', url: baseURL, reuseExistingServer: true, timeout: 60_000 },
});
