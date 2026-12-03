import { defineConfig } from '@playwright/test'

const baseURL = 'http://127.0.0.1:5182'
export default defineConfig({
  testDir: './tests',
  workers: 1,
  timeout: 45000,
  use: { baseURL, channel: process.env.TICKETFLOW_BROWSER || 'chrome', trace: 'retain-on-failure', actionTimeout: 5000 },
  webServer: { command: 'npm run dev', url: baseURL, reuseExistingServer: false, timeout: 15000 },
})
