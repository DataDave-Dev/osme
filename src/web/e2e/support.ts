// SPDX-License-Identifier: LGPL-3.0-or-later
import { test as base, expect, type Locator, type Page } from '@playwright/test'

// The installation the browser tests build on the empty database. Values of the tests only.
export const company = 'Acme'
export const system = { username: 'system', password: 'Sistema-2026!' }
export const administrator = { givenName: 'Ana', firstSurname: 'Admin', username: 'admin', password: 'Administra-2026!' }
// access.spec.ts creates these two; the requester changes its temporary password there, the technician in its own journey.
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
  await expect(page.getByRole('row').nth(1)).toContainText(title)
}

/** Changes the temporary password an account signed in with, which is the only thing it can do. */
export async function changeTemporaryPassword(page: Page, temporary: string, password: string) {
  await page.getByLabel('Contraseña actual').fill(temporary)
  await page.getByLabel('Contraseña nueva', { exact: true }).fill(password)
  await page.getByLabel('Repetir contraseña nueva').fill(password)
  await page.getByRole('button', { name: 'Cambiar contraseña' }).click()
}

/**
 * The test of every browser file: it fails when the browser says the content policy of the server
 * stopped something. What the policy stops is never asked for, so nothing else would notice.
 */
export const test = base.extend({
  page: async ({ page }, run) => {
    const stopped: string[] = []
    page.on('console', (said) => {
      // Chromium writes "Content Security Policy"; Firefox, "Content-Security-Policy".
      if (said.type() === 'error' && /content[- ]security[- ]policy/i.test(said.text())) stopped.push(said.text())
    })
    await run(page)
    expect(stopped).toEqual([])
  },
})
