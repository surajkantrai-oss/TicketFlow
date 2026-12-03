import { defineConfig } from '@playwright/test'

const external = process.env.TICKETFLOW_BROWSER_URL
const baseURL = external || 'http://127.0.0.1:5182'
export default defineConfig({
  testDir: './tests',
  workers: 1,
  timeout: 45000,
  use: { baseURL, channel: process.env.TICKETFLOW_BROWSER || 'chrome', trace: 'off', screenshot: 'off', video: 'off', actionTimeout: 5000 },
  webServer: external ? undefined : { command: 'npm run dev', url: baseURL, reuseExistingServer: false, timeout: 15000 },
})
