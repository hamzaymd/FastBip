import { defineConfig, devices } from '@playwright/test'

/**
 * E2E tests run against a deployed FastBip instance. Point them at the local
 * production-parity container (http://127.0.0.1:8084) or another environment:
 *   FASTBIP_E2E_URL=https://fastbip.example.com npx playwright test
 */
export default defineConfig({
  testDir: './e2e',
  timeout: 60_000,
  expect: { timeout: 10_000 },
  fullyParallel: false,
  retries: 0,
  reporter: [['list']],
  use: {
    baseURL: process.env.FASTBIP_E2E_URL ?? 'http://127.0.0.1:8084',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'] },
    },
  ],
})
