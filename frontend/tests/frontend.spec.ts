import { expect, test } from '@playwright/test'
import { mockedSignIn } from './sign-in'

test('zero summary, controlled HTTP failure and retry', async ({ page }) => {
  let fail = true
  await page.route('**/api/tickets/summary', (route) => fail
    ? route.fulfill({ status: 503, json: { title: 'Unavailable' } })
    : route.fulfill({ json: { total: 0, by_status: { open: 0, in_progress: 0, closed: 0 }, by_priority: { low: 0, medium: 0, high: 0 } } }))
  await page.goto('/')
  await expect(page.getByRole('alert')).toContainText('unavailable')
  await expect(page.getByTestId('metric-total')).toHaveCount(0)
  fail = false
  await page.getByRole('button', { name: 'Retry' }).click()
  await expect(page.getByTestId('metric-total')).toHaveText('0')
  await expect(page.getByText('No tickets yet.', { exact: false })).toBeVisible()
})

test('validates create, maps ProblemDetails, prevents repeat submit and preserves values', async ({ page }) => {
  await page.route('**/api/tickets/summary', (route) => route.fulfill({
    json: { total: 0, by_status: { open: 0, in_progress: 0, closed: 0 }, by_priority: { low: 0, medium: 0, high: 0 } },
  }))
  let submissions = 0
  let respond = () => {}
  const pending = new Promise<void>((resolve) => { respond = resolve })
  await page.route('**/api/tickets', async (route) => {
    submissions++
    await pending
    await route.fulfill({ status: 400, contentType: 'application/problem+json', body: JSON.stringify({
      title: 'Validation failed', errors: { Title: ['Server rejected that title.'] },
    }) })
  })
  await page.goto('/')
  const trigger = page.getByRole('button', { name: 'New ticket' })
  await mockedSignIn(page)
  await trigger.click()
  const dialog = page.getByRole('dialog')
  const title = dialog.getByRole('textbox', { name: 'Title' })
  await title.fill('   ')
  await dialog.getByRole('button', { name: 'Create ticket' }).click()
  await expect(dialog.getByText('Enter a title.')).toBeVisible()
  expect(submissions).toBe(0)
  await title.fill('Printer offline')
  await dialog.getByRole('button', { name: 'Create ticket' }).click()
  await expect(dialog.getByRole('button', { name: 'Saving…' })).toBeDisabled()
  respond()
  await expect(dialog.getByText('Server rejected that title.')).toBeVisible()
  await expect(title).toHaveValue('Printer offline')
  expect(submissions).toBe(1)
  await page.keyboard.press('Escape')
  await expect(dialog).toHaveCount(0)
  await expect(trigger).toBeFocused()
})
