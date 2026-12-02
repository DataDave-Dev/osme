// SPDX-License-Identifier: LGPL-3.0-or-later
import { expect, type Page } from '@playwright/test'
import { changeTemporaryPassword, raiseTicket, requester, signIn, technician, test } from './support.ts'

// What a PNG starts with, and enough after it: the server reads what a file is from its content.
const png = Buffer.concat([Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]), Buffer.alloc(56)])

/** The two places of the detail of a ticket where it is talked over, in the browser of one account. */
function talkOf(page: Page) {
  const conversation = page.getByRole('region', { name: 'Conversación' })
  return { conversation, attachments: page.getByRole('region', { name: 'Adjuntos' }), lines: conversation.locator('ol.activity > li') }
}

// One test for the whole conversation, with the accounts access.spec.ts leaves. Each account signs
// in once, in a browser of its own, and the requester's stays open while the technician answers:
// the server lets ten sign-ins a minute through from one address.
test('a requester comments and attaches, the technician answers and leaves an internal note, and the requester never sees it', async ({ page, browser, baseURL }) => {
  const title = `No imprime la impresora de recepción ${Date.now()}`
  const { conversation, attachments, lines } = talkOf(page)

  // The requester raises a ticket and talks it over: a comment with a capture, and a file of the ticket itself.
  await signIn(page, requester.username, requester.password)
  await raiseTicket(page, title, 'Desde ayer no sale nada por la bandeja 2.')
  await page.getByRole('link', { name: title }).click()
  await expect(attachments.getByText('Todavía no hay adjuntos.')).toBeVisible()

  // A comment with nothing in it does not travel.
  await conversation.getByRole('button', { name: 'Comentar' }).click()
  await expect(conversation.getByLabel('Comentario')).toHaveAccessibleDescription('Escribe un comentario o adjunta un archivo.')

  await conversation.getByLabel('Comentario').fill('Sigue sin imprimir.\nYa la reinicié dos veces.')
  await conversation.getByLabel('Adjuntar').setInputFiles({ name: 'captura.png', mimeType: 'image/png', buffer: png })
  await expect(conversation.getByRole('button', { name: 'Quitar captura.png' })).toBeVisible()
  await conversation.getByRole('button', { name: 'Comentar' }).click()

  await expect(lines).toHaveCount(1)
  await expect(lines.first()).toContainText('Sigue sin imprimir.')
  await expect(lines.first()).toContainText(requester.name)
  await expect(lines.first().getByRole('link', { name: 'Descargar captura.png' })).toBeVisible()
  await expect(conversation.getByLabel('Comentario')).toHaveValue('')
  // The file went with the comment: it is not one of the ticket itself.
  await expect(attachments.getByText('Todavía no hay adjuntos.')).toBeVisible()

  await attachments.getByLabel('Adjuntar').setInputFiles({ name: 'error.log', mimeType: 'text/plain', buffer: Buffer.from('E1: sin papel\n') })
  await expect(attachments.getByRole('link', { name: 'Descargar error.log' })).toBeVisible()
  await expect(attachments.getByRole('listitem').filter({ hasText: 'error.log' })).toContainText('14 B')

  // A file of a kind that is not taken says why next to it, and what is there stays.
  await attachments.getByLabel('Adjuntar').setInputFiles({ name: 'instalador.exe', mimeType: 'application/octet-stream', buffer: Buffer.from('MZ') })
  await expect(attachments.getByRole('alert')).toContainText('instalador.exe')
  await expect(attachments.getByRole('alert')).toContainText('Ese tipo de archivo no se permite.')
  await expect(attachments.getByRole('link', { name: 'Descargar error.log' })).toBeVisible()

  // Downloading saves the file under its name: nothing uploaded is ever shown inside a page.
  const saving = page.waitForEvent('download')
  await attachments.getByRole('link', { name: 'Descargar error.log' }).click()
  expect((await saving).suggestedFilename()).toBe('error.log')
  await expect(page.getByRole('region', { name: 'Conversación' })).toBeVisible()

  // The technician, at its own desk, sees it all, answers and leaves a note for the desk only.
  const deskBrowser = await browser.newContext({ baseURL, ignoreHTTPSErrors: true })
  const desk = await deskBrowser.newPage()
  const atDesk = talkOf(desk)
  await signIn(desk, technician.username, technician.temporary)
  await changeTemporaryPassword(desk, technician.temporary, technician.password)
  await desk.getByRole('link', { name: title }).click()
  await expect(atDesk.conversation).toContainText('Sigue sin imprimir.')
  await expect(atDesk.conversation.getByRole('link', { name: 'Descargar captura.png' })).toBeVisible()
  // With the permission to read the history, the movements go in the same timeline.
  await expect(atDesk.conversation).toContainText('Adjunto: error.log (14 B)')

  await atDesk.conversation.getByLabel('Comentario').fill('Voy para allá en diez minutos.')
  await atDesk.conversation.getByRole('button', { name: 'Comentar' }).click()
  await expect(atDesk.lines.first()).toContainText('Voy para allá en diez minutos.')

  await atDesk.conversation.getByLabel('Comentario').fill('El tóner está agotado; hay que pedir otro a compras.')
  await atDesk.conversation.getByRole('checkbox', { name: 'Nota interna' }).check()
  await atDesk.conversation.getByRole('button', { name: 'Comentar' }).click()
  await expect(atDesk.lines.first()).toContainText('El tóner está agotado')
  await expect(atDesk.lines.first().locator('.tag')).toHaveText('Nota interna')
  await expect(atDesk.lines.first()).toContainText(technician.name)
  await deskBrowser.close()

  // The requester looks again: the answer is there, and the note does not exist for them.
  await page.reload()
  await expect(lines).toHaveCount(2)
  await expect(lines.first()).toContainText('Voy para allá en diez minutos.')
  await expect(lines.first()).toContainText(technician.name)
  await expect(conversation).not.toContainText('tóner')
  await expect(conversation.getByText('Nota interna')).toHaveCount(0)
  // Their own file is theirs to remove, and what is left says only that there was one.
  await expect(attachments.getByRole('button', { name: 'Quitar error.log' })).toBeVisible()
  await attachments.getByRole('button', { name: 'Quitar error.log' }).click()
  await expect(attachments.getByRole('listitem').first()).toContainText('Adjunto quitado')
  await expect(attachments.getByRole('link')).toHaveCount(0)
})
