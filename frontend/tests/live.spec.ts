import { randomUUID } from 'node:crypto'
import { expect, test } from '@playwright/test'
import { liveSignIn } from './sign-in'
import type { Ticket } from '../src/types/ticket'
import type { Summary } from '../src/features/tickets/api'

test.skip(process.env.TICKETFLOW_LIVE !== '1', 'Start the real backend and set TICKETFLOW_LIVE=1.')

test('live SQL-backed create, search, filter, page, details, status, edit and delete', async ({ page, request }) => {
  const api = '/api/tickets'
  const prefix = `Phase 2 verification ${randomUUID()}`
  const title = prefix + ' browser'
  const ids = new Set<string>()
  const summary = async () => (await (await request.get(api + '/summary')).json()) as Summary
  await page.goto('/')
  const initial = await summary()
  await expect(page.getByTestId('metric-total')).toHaveText(initial.total.toLocaleString())
  const headers = { Authorization: `Bearer ${await liveSignIn(page)}` }

  try {
    for (let index = 0; index < 5; index++) {
      const seed = await request.post(api, { headers, data: { title: `${prefix} seed ${index}` } })
      expect(seed.status()).toBe(201)
      ids.add(((await seed.json()) as Ticket).id)
    }
    await page.getByRole('button', { name: 'New ticket' }).click()
    const dialog = page.getByRole('dialog')
    await dialog.getByRole('textbox', { name: 'Title' }).fill(title)
    await dialog.getByRole('textbox', { name: 'Description' }).fill('<b>Rendered as text</b>')
    await dialog.getByLabel('Priority').selectOption('high')
    const created = page.waitForResponse((response) => response.request().method() === 'POST' && response.url().endsWith(api))
    await dialog.getByRole('button', { name: 'Create ticket' }).click()
    const createdResponse = await created
    expect(createdResponse.status()).toBe(201)
    const ticket = (await createdResponse.json()) as Ticket
    ids.add(ticket.id)
    await expect(page.getByText('Ticket created.')).toBeVisible()
    const view = page.getByRole('button', { name: 'View ' + title, exact: true })
    await expect(view).toBeVisible()

    const search = page.getByRole('searchbox', { name: 'Search titles' })
    const filtered = page.waitForRequest((request) => {
      const url = new URL(request.url())
      return url.pathname === api && url.searchParams.get('search') === prefix && url.searchParams.get('page') === '1'
    })
    await search.fill(prefix)
    await filtered
    await page.getByLabel('Rows per page').selectOption('5')
    await expect(page.getByText('Page 1 of 2')).toBeVisible()
    await page.getByRole('button', { name: 'Next page' }).click()
    await expect(page.getByText('Page 2 of 2')).toBeVisible()
    const seedView = page.getByRole('button', { name: 'View ' + prefix + ' seed 0', exact: true })
    await seedView.click()
    await dialog.getByRole('button', { name: 'Delete ticket' }).click()
    await dialog.getByRole('button', { name: 'Delete ticket' }).click()
    await expect(page.getByText('Page 1 of 1')).toBeVisible()
    const statusFilter = page.getByRole('combobox', { name: 'Status', exact: true })
    await statusFilter.selectOption('closed')
    await expect(page.getByText('No matching tickets')).toBeVisible()
    await statusFilter.selectOption('open')
    await expect(page.getByText('Page 1 of 1')).toBeVisible()
    await view.click()
    await expect(dialog.getByText(ticket.id, { exact: true })).toBeVisible()
    await expect(dialog.getByText('<b>Rendered as text</b>')).toBeVisible()
    await expect(dialog.getByText('High', { exact: true })).toBeVisible()
    await dialog.getByLabel('Change status').selectOption('in_progress')
    await dialog.getByRole('button', { name: 'Update status' }).click()
    await expect(dialog.getByText('Status updated.')).toBeVisible()
    expect((await summary()).by_status.in_progress).toBe(initial.by_status.in_progress + 1)

    await dialog.getByRole('button', { name: 'Edit ticket' }).click()
    await expect(dialog.getByRole('textbox', { name: 'Description' })).toHaveValue('<b>Rendered as text</b>')
    await dialog.getByLabel('Priority').selectOption('low')
    await dialog.getByRole('button', { name: 'Save changes' }).click()
    await expect(page.getByText('Ticket updated.')).toBeVisible()
    await expect(search).toHaveValue(prefix)
    await statusFilter.selectOption('in_progress')
    await view.click()
    await expect(dialog.getByText('Low', { exact: true })).toBeVisible()
    await dialog.getByRole('button', { name: 'Delete ticket' }).click()
    await expect(dialog.getByText('permanently removes', { exact: false })).toBeVisible()
    await dialog.getByRole('button', { name: 'Cancel' }).click()
    await expect(dialog.getByRole('heading', { name: 'Ticket details' })).toBeVisible()
    await dialog.getByRole('button', { name: 'Delete ticket' }).click()
    await dialog.getByRole('button', { name: 'Delete ticket' }).click()
    await expect(page.getByText('Ticket deleted.')).toBeVisible()
    await expect(view).toHaveCount(0)
    expect((await request.get(api + '/' + ticket.id)).status()).toBe(404)
    ids.delete(ticket.id)
    await page.getByRole('button', { name: 'Overview', exact: true }).click()
    await expect(page.getByTestId('metric-total')).toHaveText((initial.total + 4).toLocaleString())
    await expect(page.getByTestId('metric-in_progress')).toHaveText(initial.by_status.in_progress.toLocaleString())
  } finally {
    for (const id of ids) {
      const response = await request.delete(api + '/' + id, { headers })
      expect([204, 404]).toContain(response.status())
    }
  }
})

for (const width of [1440, 1024, 768, 390, 360]) {
  test(`live responsive dashboard, list and dialog at ${width}px`, async ({ page }, info) => {
    await page.setViewportSize({ width, height: 900 })
    await page.goto('/')
    await liveSignIn(page)
    await expect(page.getByTestId('metric-total')).toBeVisible()
    const noOverflow = () => page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)
    expect(await noOverflow()).toBe(true)
    await page.screenshot({ path: info.outputPath('overview.png'), fullPage: true })
    if (width <= 880) await page.getByRole('button', { name: 'Open navigation' }).click()
    await page.getByRole('button', { name: 'Open tickets', exact: true }).click()
    await expect(page.getByRole('combobox', { name: 'Status', exact: true })).toHaveValue('open')
    await expect(page.getByText(/matching tickets?/)).toBeVisible()
    expect(await noOverflow()).toBe(true)
    await page.getByRole('button', { name: 'New ticket' }).click()
    const dialog = page.getByRole('dialog')
    await expect(dialog.getByRole('textbox', { name: 'Title' })).toBeFocused()
    expect(await noOverflow()).toBe(true)
    await page.screenshot({ path: info.outputPath('create-dialog.png'), fullPage: true })
    await page.keyboard.press('Escape')
    await expect(page.getByRole('button', { name: 'New ticket' })).toBeFocused()
  })
}
