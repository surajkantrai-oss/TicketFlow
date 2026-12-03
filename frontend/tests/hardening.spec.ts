import { expect, test } from '@playwright/test'
import { mockedSignIn } from './sign-in'

const summary = { total: 1, by_status: { open: 1, in_progress: 0, closed: 0 }, by_priority: { low: 0, medium: 1, high: 0 } }
const title = 'Synthetic ticket ' + 'LongTitle'.repeat(11)
const ticket = {
  id: '00000000-0000-4000-8000-000000000001', title,
  description: '<strong>Synthetic notes</strong>\n' + 'LongDescription'.repeat(32),
  status: 'open', priority: 'medium',
  created_at: '2026-12-03T10:00:00+00:00', updated_at: '2026-12-03T10:00:00+00:00',
}
const list = { items: [ticket], page: 1, page_size: 20, total_count: 1, total_pages: 1 }

test('rejects wrong-shaped successful JSON and recovers on retry', async ({ page }) => {
  let valid = false
  await page.route('**/api/tickets/summary', (route) => route.fulfill({ json: valid ? summary : { total: 1 } }))
  await page.goto('/')
  await expect(page.getByRole('alert')).toContainText('invalid response')
  await expect(page.getByTestId('metric-total')).toHaveCount(0)
  valid = true
  await page.getByRole('button', { name: 'Retry' }).click()
  await expect(page.getByTestId('metric-total')).toHaveText('1')
})

test('cancels an obsolete slow search and preserves the current result', async ({ page }) => {
  await page.route('**/api/tickets/summary', (route) => route.fulfill({ json: summary }))
  let releaseSlow = () => {}
  const pending = new Promise<void>((resolve) => { releaseSlow = resolve })
  await page.route('**/api/tickets?**', async (route) => {
    const search = new URL(route.request().url()).searchParams.get('search')
    if (search === 'older') {
      await pending
      await route.fulfill({ json: list })
      return
    }
    await route.fulfill({ json: search === 'newer' ? { ...list, items: [], total_count: 0, total_pages: 0 } : list })
  })
  await page.goto('/')
  await page.getByRole('button', { name: 'All tickets' }).click()
  const search = page.getByRole('searchbox', { name: 'Search titles' })
  const oldRequest = page.waitForRequest((request) => request.url().includes('search=older'))
  await search.fill('older')
  await oldRequest
  const aborted = page.waitForEvent('requestfailed', (request) => request.url().includes('search=older'))
  try {
    await search.fill('newer')
    await aborted
    await expect(page.getByRole('heading', { name: 'No matching tickets' })).toBeVisible()
  } finally {
    releaseSlow()
  }
})

test('times out slow reads and allows a retry', async ({ page }) => {
  await page.addInitScript(() => {
    const nativeTimeout = AbortSignal.timeout.bind(AbortSignal)
    AbortSignal.timeout = (milliseconds) => nativeTimeout(milliseconds === 10000 ? 100 : milliseconds)
  })
  let slow = true
  await page.route('**/api/tickets/summary', async (route) => {
    if (slow) await new Promise((resolve) => setTimeout(resolve, 300))
    await route.fulfill({ json: summary })
  })
  await page.goto('/')
  await expect(page.getByRole('alert')).toContainText('timed out')
  slow = false
  await page.getByRole('button', { name: 'Retry' }).click()
  await expect(page.getByTestId('metric-total')).toHaveText('1')
})

test('coalesces rapid submissions and preserves input after a failed write', async ({ page }) => {
  await page.route('**/api/tickets/summary', (route) => route.fulfill({ json: summary }))
  let submissions = 0
  let respond = () => {}
  const pending = new Promise<void>((resolve) => { respond = resolve })
  await page.route('**/api/tickets', async (route) => {
    submissions++
    await pending
    await route.fulfill({ status: 500, json: { detail: 'Synthetic private diagnostic' } })
  })
  await page.goto('/')
  await mockedSignIn(page)
  await page.getByRole('button', { name: 'New ticket' }).click()
  const dialog = page.getByRole('dialog')
  const input = dialog.getByRole('textbox', { name: 'Title' })
  await input.fill('Synthetic write')
  await dialog.locator('form').evaluate((form) => {
    for (let i = 0; i < 3; i++) form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
  })
  await expect(dialog.getByRole('button', { name: 'Saving…' })).toBeDisabled()
  respond()
  await expect(dialog.getByRole('alert')).toContainText('unavailable')
  await expect(dialog.getByText('Synthetic private diagnostic')).toHaveCount(0)
  await expect(input).toHaveValue('Synthetic write')
  await expect(dialog.getByRole('button', { name: 'Create ticket' })).toBeEnabled()
  expect(submissions).toBe(1)
})

for (const width of [1440, 1024, 768, 390, 360]) {
  test(`synthetic long content and keyboard dialog states at ${width}px`, async ({ page }, info) => {
    await page.setViewportSize({ width, height: 900 })
    await page.route('**/api/tickets/summary', (route) => route.fulfill({ json: summary }))
    await page.route('**/api/tickets?**', (route) => route.fulfill({ json: list }))
    await page.route('**/api/tickets/' + ticket.id, (route) => route.fulfill({ json: ticket }))
    await page.goto('/')
    await mockedSignIn(page)
    await expect(page.getByTestId('metric-total')).toHaveText('1')
    if (width <= 880) await page.getByRole('button', { name: 'Open navigation' }).press('Enter')
    await page.getByRole('button', { name: 'All tickets' }).click()
    const trigger = page.getByRole('button', { name: 'View ' + title, exact: true })
    await expect(trigger).toBeVisible()
    const noOverflow = () => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)
    expect(await noOverflow()).toBe(true)
    if (width === 1440 || width === 360) await page.screenshot({ path: info.outputPath('tickets.png'), fullPage: true })
    await trigger.press('Enter')
    const dialog = page.getByRole('dialog')
    await expect(dialog.getByText(ticket.description, { exact: false })).toBeVisible()
    await expect(dialog.locator('.description strong')).toHaveCount(0)
    expect(await noOverflow()).toBe(true)
    if (width === 1440 || width === 360) await page.screenshot({ path: info.outputPath('details.png') })
    await dialog.getByRole('button', { name: 'Edit ticket' }).click()
    await expect(dialog.getByRole('textbox', { name: 'Title' })).toBeFocused()
    await dialog.getByRole('button', { name: 'Cancel' }).click()
    await dialog.getByRole('button', { name: 'Delete ticket' }).click()
    await expect(dialog.getByRole('button', { name: 'Cancel' })).toBeFocused()
    await page.keyboard.press('Escape')
    await expect(trigger).toBeFocused()
  })
}
