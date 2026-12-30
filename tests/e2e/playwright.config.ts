import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: './specs',
  workers: 1,
  retries: 0,
  forbidOnly: !!process.env.CI,
  timeout: 90_000,
  expect: { timeout: 12_000 },
  reporter: 'list',
  projects: [
    { name: 'windows-size', use: { viewport: { width: 1440, height: 900 } } },
    { name: 'tablet-size', use: { viewport: { width: 768, height: 1024 } } },
    { name: 'narrow', use: { viewport: { width: 375, height: 812 } } },
  ],
});
