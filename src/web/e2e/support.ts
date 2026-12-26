// SPDX-License-Identifier: LGPL-3.0-or-later
import { type BrowserContext, test as base, expect, type Locator, type Page } from '@playwright/test'

// The installation the browser tests build on the empty database. Values of the tests only.
export const company = 'Acme'
export const system = { username: 'system', password: 'Sistema-2026!' }
export const administrator = { givenName: 'Ana', firstSurname: 'Admin', username: 'admin', password: 'Administra-2026!' }
// access.spec.ts creates these two; the requester changes its temporary password there, the technician in language-and-phone.spec.ts.
export const requester = { name: 'Sofía Solís', username: 'sofia.solis', temporary: 'Temporal-1234', password: 'Propia-5678!' }
export const technician = { name: 'Tomás Téllez', username: 'tomas.tellez', temporary: 'Temporal-9876', password: 'Propia-6789!' }

/** Signs in from the entrance screen and waits for whatever comes after it. */
export async function signIn(page: Page, username: string, password: string) {
  await page.goto('/')
  await expect(page.getByRole('heading', { name: 'Entrar' })).toBeVisible()
  await page.getByLabel('Usuario', { exact: true }).fill(username)
  await page.getByLabel('Contraseña', { exact: true }).fill(password)
  await page.getByRole('button', { name: 'Entrar' }).click()
  await expect(page.getByRole('heading', { name: 'Entrar' })).toBeHidden()
}

/**
 * Leaves from the menu of the account and waits for the entrance. Going anywhere before the
 * server has answered could cut the request short and leave the session open.
 */
export async function signOut(page: Page, account: string) {
  await page.getByRole('button', { name: account }).click()
  await page.getByRole('menuitem', { name: 'Salir' }).click()
  await expect(page.getByRole('heading', { name: 'Entrar' })).toBeVisible()
}

/** What the page sends to the server that is not a reading, from now on: what a form held back never shows up here. */
export function sentToServer(page: Page): string[] {
  const sent: string[] = []
  page.on('request', (request) => {
    if (request.method() !== 'GET') sent.push(`${request.method()} ${new URL(request.url()).pathname}`)
  })
  return sent
}

export const REQUIRED = 'Este dato es obligatorio.'

/**
 * Confirms a review. A review does not answer for half a second after it arrives, so that a
 * double click on the step before cannot confirm it: the click is repeated until it takes.
 */
export async function confirmReview(page: Page, button: string, done: Locator) {
  await expect(async () => {
    if (!(await done.isVisible())) await page.getByRole('button', { name: button }).click({ timeout: 500 }).catch(() => {})
    await expect(done).toBeVisible({ timeout: 500 })
  }).toPass()
}

/** Raises a ticket from the list of tickets, sees its detail open and goes back to the list, with it on top. */
export async function raiseTicket(page: Page, title: string, description: string) {
  await page.goto('/#/itdesk.ticket')
  await page.locator('a[href="#/itdesk.ticket/new"]').first().click()
  await page.getByLabel('Título').fill(title)
  await page.getByLabel('Descripción').fill(description)
  await page.getByRole('button', { name: 'Guardar' }).click()
  // Saving opens the detail of the ticket just raised (change 0-3-3).
  await expect(page.locator('dl.record')).toContainText(title)
  await page.getByRole('link', { name: 'Volver a la lista' }).click()
  // Not by its place among the rows: on a phone the one of the headings is not there.
  await expect(page.locator('tbody tr').first()).toContainText(title)
}

/** Changes the temporary password an account signed in with, which is the only thing it can do. */
export async function changeTemporaryPassword(page: Page, temporary: string, password: string) {
  await page.getByLabel('Contraseña actual').fill(temporary)
  await page.getByLabel('Contraseña nueva', { exact: true }).fill(password)
  await page.getByLabel('Repetir contraseña nueva').fill(password)
  await page.getByRole('button', { name: 'Cambiar contraseña' }).click()
}

/**
 * The page does not scroll sideways, nothing to be used falls outside of it, no text is cut and, on a phone,
 * every control is tall enough for a finger. From 768 px on, a wide table may scroll inside its card, and
 * what is in it is reached that way; a menu that floats over it is not. The links inside a text, the
 * title of a card and the breadcrumbs are text, not controls.
 */
export async function expectFits(page: Page, where: string) {
  // As text: these files are checked without the types of the browser.
  const wrong = () => page.evaluate<string[]>(`(async () => {
    // What is still coming in is neither where nor as visible as it will be: wait for it to arrive.
    await Promise.all(document.getAnimations().filter((one) => one.effect.getTiming().iterations !== Infinity).map((one) => one.finished.catch(() => {})))
    const wide = document.documentElement.scrollWidth
    const found = wide > innerWidth ? ['the page is ' + wide + ' px wide in ' + innerWidth] : []
    const controls = 'button, a.button, #sidebar a, [role="menuitem"], select, textarea, label.choice, input:not([type="checkbox"], [type="radio"], [type="file"])'
    for (const control of document.querySelectorAll(controls)) {
      const box = control.getBoundingClientRect()
      if (box.width <= 1 || box.height <= 1 || !control.checkVisibility({ visibilityProperty: true, opacityProperty: true })) continue
      const name = control.tagName.toLowerCase() + ' "' + (control.getAttribute('aria-label') || control.id || control.textContent).trim() + '"'
      const card = innerWidth >= 768 && !control.closest('.menu') && control.closest('.table-scroll')
      const scrolls = card && card.scrollWidth > card.clientWidth && card.getBoundingClientRect().right <= innerWidth
      if (!scrolls && (box.left < -0.5 || box.right > innerWidth + 0.5)) found.push(name + ' goes from ' + Math.round(box.left) + ' to ' + Math.round(box.right))
      if (innerWidth < 768 && box.height < 43.99) found.push(name + ' is ' + box.height.toFixed(1) + ' px tall')
    }
    // What holds a text may be wide enough for itself and still hide the end of it.
    const texts = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT, (one) => (one.data.trim() ? 1 : 2))
    while (texts.nextNode()) {
      const holder = texts.currentNode.parentElement
      // What is typed scrolls inside its control.
      if (holder.matches('textarea, option, script, style') || !holder.checkVisibility({ visibilityProperty: true, opacityProperty: true })) continue
      const range = document.createRange()
      range.selectNodeContents(texts.currentNode)
      const text = range.getBoundingClientRect()
      const said = '"' + texts.currentNode.data.trim().slice(0, 60) + '"'
      let cut = text.left < -0.5 || text.right > innerWidth + 0.5
      for (let box = holder; box && box !== document.body; box = box.parentElement) {
        const { overflowX, overflowY } = getComputedStyle(box)
        const edge = box.getBoundingClientRect()
        // Only for a screen reader: it is not there for the eyes. And a wide table is reached by scrolling.
        if (edge.width <= 1 || edge.height <= 1 || (innerWidth >= 768 && box.matches('.table-scroll'))) { cut = false; break }
        if (overflowX !== 'visible' && (text.left < edge.left - 0.5 || text.right > edge.right + 0.5)) cut = true
        if (/hidden|clip/.test(overflowY) && (text.top < edge.top - 0.5 || text.bottom > edge.bottom + 0.5)) cut = true
      }
      if (cut) found.push(said + ' is cut')
    }
    return found
  })()`)
  // Soft: one run says everything that does not fit, and not only the first of it.
  await expect.configure({ soft: true }).poll(wrong, { message: where }).toEqual([])
}

/**
 * The test of every browser file: it fails when the browser says the content policy of the server
 * stopped something. What the policy stops is never asked for, so nothing else would notice.
 */
export const test = base.extend<object, { administratorState: Awaited<ReturnType<BrowserContext['storageState']>> }>({
  page: async ({ page }, run) => {
    const stopped: string[] = []
    page.on('console', (said) => {
      // Chromium writes "Content Security Policy"; Firefox, "Content-Security-Policy".
      if (said.type() === 'error' && /content[- ]security[- ]policy/i.test(said.text())) stopped.push(said.text())
    })
    await run(page)
    expect(stopped).toEqual([])
  },
  // The administrator access.spec.ts leaves after the initial setup, signed in once for every file
  // that starts from it: the server lets ten sign-ins a minute through from one address, and these
  // files together are at that.
  administratorState: [
    async ({ browser }, provide, info) => {
      const { baseURL, locale } = info.project.use
      const context = await browser.newContext({ baseURL, locale, ignoreHTTPSErrors: true })
      await signIn(await context.newPage(), administrator.username, administrator.password)
      const state = await context.storageState()
      await context.close()
      await provide(state)
    },
    { scope: 'worker' },
  ],
})
