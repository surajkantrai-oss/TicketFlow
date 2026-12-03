import { expect, test } from '@playwright/test'
import { liveSignIn, mockedSignIn } from './sign-in'

test('mobile login supports keyboard, validation and continuing as a guest', async ({ page }, info) => {
  await page.setViewportSize({ width: 360, height: 780 })
  await page.goto('/')
  await page.getByRole('button', { name: 'Sign in', exact: true }).press('Enter')
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible()
  await expect(page.getByRole('textbox', { name: 'Email' })).toBeFocused()
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  await page.screenshot({ path: info.outputPath('login-mobile.png') })
  await page.getByRole('button', { name: 'Sign in', exact: true }).click()
  await expect(page.getByText('Enter your email.')).toBeVisible()
  await expect(page.getByText('Enter your password.')).toBeVisible()
  await page.getByRole('button', { name: 'Show password' }).press('Enter')
  await expect(page.getByLabel('Password', { exact: true })).toHaveAttribute('type', 'text')
  await page.getByRole('button', { name: 'Continue as guest' }).press('Enter')
  await expect(page.getByText('Guest · Read only')).toBeVisible()
  await expect(page.getByRole('button', { name: 'New ticket' })).toHaveCount(0)
})

test('login shows a network error without leaving the form', async ({ page }) => {
  await page.route('**/api/auth/login', (route) => route.abort())
  await page.goto('/')
  await page.getByRole('button', { name: 'Sign in', exact: true }).click()
  await page.getByRole('textbox', { name: 'Email' }).fill('synthetic@example.test')
  await page.getByLabel('Password', { exact: true }).fill('synthetic-value')
  await page.getByRole('button', { name: 'Sign in', exact: true }).click()
  await expect(page.getByRole('alert').filter({ hasText: 'Could not reach' })).toBeVisible()
  await expect(page.getByRole('textbox', { name: 'Email' })).toHaveValue('synthetic@example.test')
})

test('client expiration returns the workspace to read-only mode', async ({ page }) => {
  await page.goto('/')
  await mockedSignIn(page, 2000)
  await expect(page.getByRole('button', { name: 'New ticket' })).toBeVisible()
  await expect(page.getByText('Your session ended.', { exact: false })).toBeVisible()
  await expect(page.getByRole('button', { name: 'New ticket' })).toHaveCount(0)
})

test('a rejected authenticated write closes the editor and requires sign-in', async ({ page }) => {
  let authorizedRequestCount = 0
  await page.route('**/api/tickets', async (route) => {
    if ((await route.request().headerValue('authorization'))?.startsWith('Bearer ')) authorizedRequestCount++
    await route.fulfill({ status: 401, json: { title: 'Unauthorized' } })
  })
  await page.goto('/')
  await mockedSignIn(page)
  await page.getByRole('button', { name: 'New ticket' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByRole('textbox', { name: 'Title' }).fill('Synthetic rejected write')
  await dialog.getByRole('button', { name: 'Create ticket' }).click()
  await expect(dialog).toHaveCount(0)
  await expect(page.getByText('Your session ended.', { exact: false })).toBeVisible()
  expect(authorizedRequestCount).toBe(1)
})

test('live guest policy, invalid credentials, sign-in, refresh and sign-out', async ({ page, request }, info) => {
  test.skip(process.env.TICKETFLOW_LIVE !== '1', 'Requires the isolated live API and account.')
  await page.goto('/')
  await expect(page.getByTestId('metric-total')).toBeVisible()
  expect((await request.post('/api/tickets', { data: { title: 'Guest attempted write' } })).status()).toBe(401)

  await page.getByRole('button', { name: 'Sign in', exact: true }).click()
  await page.screenshot({ path: info.outputPath('login-desktop.png') })
  await page.getByRole('textbox', { name: 'Email' }).fill('unknown@example.test')
  await page.getByLabel('Password', { exact: true }).fill('deliberately-invalid')
  await page.getByRole('button', { name: 'Sign in', exact: true }).click()
  await expect(page.getByText('Invalid email or password.')).toBeVisible()
  await page.getByRole('button', { name: 'Continue as guest' }).click()

  const token = await liveSignIn(page)
  const me = await request.get('/api/auth/me', { headers: { Authorization: `Bearer ${token}` } })
  expect(me.status()).toBe(200)
  expect(Object.keys(await me.json()).sort()).toEqual(['display_name', 'email', 'id'])
  await expect(page.getByRole('button', { name: 'New ticket' })).toBeVisible()
  expect(await page.evaluate(() => localStorage.length + sessionStorage.length)).toBe(0)
  await page.reload()
  await expect(page.getByText('Guest · Read only')).toBeVisible()
  await liveSignIn(page)
  await page.getByRole('button', { name: 'Sign out' }).click()
  await expect(page.getByText('Guest · Read only')).toBeVisible()
  await expect(page.getByRole('button', { name: 'New ticket' })).toHaveCount(0)
})
