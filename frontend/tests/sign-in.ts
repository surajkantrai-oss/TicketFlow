import { expect, type Page } from '@playwright/test'

export async function signInThroughUi(page: Page, email: string, password: string) {
  await page.getByRole('button', { name: 'Sign in', exact: true }).click()
  await page.getByRole('textbox', { name: 'Email' }).fill(email)
  await page.getByLabel('Password', { exact: true }).fill(password)
  const pending = page.waitForResponse((response) => new URL(response.url()).pathname === '/api/auth/login'
    && response.request().method() === 'POST')
  await page.getByRole('button', { name: 'Sign in', exact: true }).click()
  const response = await pending
  expect(response.status()).toBe(200)
  await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible()
  const body = await response.json() as { access_token: string }
  return body.access_token
}

export async function mockedSignIn(page: Page, expiresAfterMs = 60000) {
  await page.route('**/api/auth/login', (route) => route.fulfill({
    json: {
      access_token: 'synthetic-session-placeholder', token_type: 'Bearer',
      expires_at: new Date(Date.now() + expiresAfterMs).toISOString(),
      user: { id: '00000000-0000-4000-8000-000000000001', email: 'fixture@example.test', display_name: 'Fixture Reviewer' },
    },
  }))
  await signInThroughUi(page, 'fixture@example.test', 'synthetic-form-value')
}

export async function liveSignIn(page: Page) {
  const email = process.env.TICKETFLOW_E2E_EMAIL
  const password = process.env.TICKETFLOW_E2E_PASSWORD
  if (!email || !password) throw new Error('Configure isolated browser test account credentials.')
  return signInThroughUi(page, email, password)
}
