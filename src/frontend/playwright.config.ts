import { defineConfig } from '@playwright/test';

const baseURL = 'http://127.0.0.1:14200';
if (!process.env['E2E_PROXY'] || !process.env['E2E_MARKER']) throw Error('Run npm run test:e2e');

export default defineConfig({
  testDir: './e2e',
  workers: 1,
  use: { browserName: 'chromium', baseURL },
  webServer: {
    command: `node node_modules/@angular/cli/bin/ng.js serve --watch=false --live-reload=false --host 127.0.0.1 --port 14200 --proxy-config "${process.env['E2E_PROXY']}"`,
    url: baseURL,
    timeout: 90000,
    reuseExistingServer: false,
  },
});
