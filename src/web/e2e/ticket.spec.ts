// SPDX-License-Identifier: LGPL-3.0-or-later
import { type BrowserContext, expect } from '@playwright/test'
import { administrator, raiseTicket, REQUIRED, sentToServer, signIn, test } from './support.ts'

// The administrator is the one access.spec.ts leaves after the initial setup. It signs in once for
// the whole file and every test starts from that session: the server lets ten sign-ins a minute
// through from one address, and these files together are at that.
let session: Awaited<ReturnType<BrowserContext['storageState']>>

test.beforeAll(async ({ browser }, info) => {
  const context = await browser.newContext({ baseURL: info.project.use.baseURL, ignoreHTTPSErrors: true })
  await signIn(await context.newPage(), administrator.username, administrator.password)
  session = await context.storageState()
  await context.close()
})

// Playwright reads what a fixture needs from this first parameter, which must be written as a pattern.
// oxlint-disable-next-line no-empty-pattern
test.use({ storageState: async ({}, provide) => provide(session) })

test.beforeEach(async ({ page }) => {
  await page.goto('/')
  // Once inside, the application takes itself to its first screen: wait for that before going anywhere.
  await expect(page).toHaveURL(/#\/itdesk\.ticket$/)
})

test('a ticket raised in the browser opens its detail, and shows up on top of the list', async ({ page }) => {
  const title = `No imprime la impresora ${Date.now()}`

  await page.goto('/#/itdesk.ticket')
  // The list goes by the plural the module declares.
  await expect(page.getByRole('heading', { name: 'Tickets', exact: true })).toBeVisible()
  await page.locator('a[href="#/itdesk.ticket/new"]').first().click()

  await page.getByLabel('Título').fill(title)
  await page.getByLabel('Descripción').fill('Desde ayer no sale nada por la bandeja 2.')
  await page.getByRole('button', { name: 'Guardar' }).click()

  // Saving opens the ticket just raised, with the way back to the list in sight (change 0-3-3).
  await expect(page).toHaveURL(/#\/itdesk\.ticket\/[0-9a-f-]{36}$/)
  await expect(page.locator('dl.record')).toContainText(title)
  await expect(page.locator('dl.record')).toContainText('Desde ayer no sale nada por la bandeja 2.')
  await page.getByRole('link', { name: 'Volver a la lista' }).click()

  const firstRow = page.getByRole('row').nth(1)
  await expect(firstRow).toContainText(title)
  // It is born with the default priority of the catalog (change 0-3-2).
  await expect(firstRow).toContainText('Media')
  await expect(firstRow.locator('time')).toBeVisible()

  await firstRow.getByRole('link', { name: title }).click()
  await expect(page.locator('dl.record')).toContainText('Desde ayer no sale nada por la bandeja 2.')
})

test('a ticket without a title is not saved and the title is marked as required', async ({ page }) => {
  await page.goto('/#/itdesk.ticket/new')
  await page.getByLabel('Descripción').fill('Desde ayer no sale nada por la bandeja 2.')
  const sent = sentToServer(page)

  await page.getByRole('button', { name: 'Guardar' }).click()

  // The form holds it back (decision 0033): the title is marked, the cursor goes to it and nothing travels.
  await expect(page.getByLabel('Título')).toHaveAccessibleDescription(REQUIRED)
  await expect(page.getByLabel('Título')).toBeFocused()
  await expect(page).toHaveURL(/#\/itdesk\.ticket\/new$/)
  await expect(page.getByLabel('Descripción')).toHaveValue('Desde ayer no sale nada por la bandeja 2.')
  expect(sent).toEqual([])
})

// One test for the whole attention of a ticket.
test('a ticket is taken, started, resolved with its solution and closed, and a stale screen is told so', async ({ page, context }) => {
  const title = `Sin red en contabilidad ${Date.now()}`
  const me = `${administrator.givenName} ${administrator.firstSurname}`
  const record = page.locator('dl.record')
  // A ticket is talked over: its history and its comments are one timeline (change 0-3-3).
  const history = page.getByRole('region', { name: 'Conversación' })

  // Whoever raises a ticket is not asked for its solution: that comes when it is resolved.
  await page.goto('/#/itdesk.ticket/new')
  await expect(page.getByLabel('Título')).toBeVisible()
  await expect(page.getByLabel('Solución')).toHaveCount(0)
  await raiseTicket(page, title, 'El switch del segundo piso no enciende.')
  // The list says the state of each ticket.
  await expect(page.getByRole('row').nth(1)).toContainText('Abierto')
  await page.getByRole('link', { name: title }).click()
  await expect(record.getByText('Abierto')).toBeVisible()
  const address = page.url()

  // The same ticket open in another tab, which will be left behind.
  const stale = await context.newPage()
  await stale.goto(address)
  await expect(stale.getByRole('button', { name: 'Iniciar' })).toBeVisible()

  // Taking it says who attends it and does not move its state.
  await page.getByRole('button', { name: 'Tomar' }).click()
  await expect(record.getByText(me)).toBeVisible()
  await expect(record.getByText('Abierto')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Tomar' })).toHaveCount(0)

  await page.getByRole('button', { name: 'Iniciar' }).click()
  await expect(record.getByText('En proceso')).toBeVisible()

  // The tab left behind is told somebody changed the ticket, and reloading shows it as it is.
  await stale.getByRole('button', { name: 'Iniciar' }).click()
  await expect(stale.getByRole('alert')).toContainText('Otra persona cambió este registro')
  await stale.getByRole('alert').getByRole('button', { name: 'Recargar' }).click()
  await expect(stale.locator('dl.record').getByText('En proceso')).toBeVisible()
  await expect(stale.getByRole('alert')).toHaveCount(0)
  await stale.close()

  // It is not resolved without its solution: the screen asks for it and nothing travels while it is empty.
  await page.getByRole('button', { name: 'Resolver' }).click()
  const sent = sentToServer(page)
  await page.getByRole('button', { name: 'Resolver' }).click()
  await expect(page.getByLabel('Solución')).toHaveAccessibleDescription(REQUIRED)
  expect(sent).toEqual([])
  await page.getByLabel('Solución').fill('Se cambió la fuente del switch.')
  await page.getByRole('button', { name: 'Resolver' }).click()
  await expect(record.getByText('Resuelto')).toBeVisible()
  await expect(record.getByText('Se cambió la fuente del switch.')).toBeVisible()

  // Editing lives on its own screen and comes back to the detail.
  await page.getByRole('link', { name: 'Editar' }).click()
  await expect(page.getByLabel('Título')).toHaveValue(title)
  await page.getByLabel('Título').fill(`${title} (piso 2)`)
  await page.getByRole('button', { name: 'Guardar' }).click()
  await expect(record.getByText(`${title} (piso 2)`)).toBeVisible()

  await page.getByRole('button', { name: 'Cerrar' }).click()
  await expect(record.getByText('Cerrado')).toBeVisible()
  // A closed ticket offers nothing.
  await expect(page.getByRole('link', { name: 'Editar' })).toHaveCount(0)
  for (const action of ['Reabrir', 'Tomar', 'Asignar']) await expect(page.getByRole('button', { name: action })).toHaveCount(0)

  // Its history says each movement, newest first.
  await expect(history.locator('ol.activity > li').first()).toContainText('Estado: Resuelto → Cerrado')
  await expect(history).toContainText('Estado: Abierto → En proceso')
  await expect(history).toContainText(`Asignado a: ${me}`)

  // The list says the state of the ticket and who attended it.
  await page.getByRole('link', { name: 'Volver a la lista' }).click()
  const row = page.getByRole('row').filter({ hasText: `${title} (piso 2)` })
  await expect(row).toContainText('Cerrado')
  await expect(row).toContainText(me)

  // And the change log of the installation has it, with its export on offer.
  await page.getByRole('navigation', { name: 'Secciones' }).getByRole('link', { name: 'Bitácora' }).click()
  await expect(page.getByRole('row').nth(1)).toContainText('Estado: Resuelto → Cerrado')
  const csv = await page.request.get((await page.getByRole('link', { name: 'Exportar CSV' }).getAttribute('href'))!)
  expect(csv.headers()['content-type']).toBe('text/csv; charset=utf-8')
  expect(await csv.text()).toContain('"Estado","Resuelto","Cerrado"')
  // And as a formatted workbook: a zip, which is what an .xlsx is.
  const workbook = await page.request.get((await page.getByRole('link', { name: 'Exportar Excel' }).getAttribute('href'))!)
  expect(workbook.headers()['content-type']).toBe('application/vnd.openxmlformats-officedocument.spreadsheetml.sheet')
  expect((await workbook.body()).subarray(0, 2).toString()).toBe('PK')
})

// The last one of the file: it leaves the catalog changed. The administrator is who raises the
// ticket: no other account signs in here (the server lets ten sign-ins a minute through).
test('a priority is added, moved up, made the default, another is deactivated, and a new ticket is born with the new one', async ({ page }) => {
  const names = () => page.getByRole('row').locator('td:first-child a')
  const marks = page.locator('.catalog-marks')

  // The catalog is reached from the navigation of its module, with its four factory values in order.
  await page.getByRole('navigation', { name: 'Secciones' }).getByRole('list', { name: 'Catálogos' }).getByRole('link', { name: 'Prioridades' }).click()
  await expect(page.getByRole('heading', { name: 'Prioridades', exact: true })).toBeVisible()
  await expect(names()).toHaveText(['Baja', 'Media', 'Alta', 'Crítica'])
  await expect(page.getByRole('row').filter({ hasText: 'Media' })).toContainText('Predeterminado')

  await page.locator('a[href="#/itdesk.priority/new"]').first().click()
  await page.getByLabel('Nombre').fill('Inmediata')
  await page.getByLabel('Tono').selectOption({ label: 'Urgente' })
  await page.getByRole('button', { name: 'Guardar' }).click()
  await expect(page.locator('dl.record')).toContainText('Inmediata')
  await page.getByRole('link', { name: 'Volver a la lista' }).click()
  await expect(names()).toHaveText(['Baja', 'Media', 'Alta', 'Crítica', 'Inmediata'])

  // Up one place, without leaving the list: the cursor stays on the button and it is said.
  await page.getByRole('button', { name: 'Subir Inmediata' }).click()
  await expect(names()).toHaveText(['Baja', 'Media', 'Alta', 'Inmediata', 'Crítica'])
  await expect(page.getByRole('button', { name: 'Subir Inmediata' })).toBeFocused()
  await expect(page.getByText('Inmediata subió al lugar 4.')).toBeAttached()

  await page.getByRole('link', { name: 'Inmediata', exact: true }).click()
  await page.getByRole('button', { name: 'Marcar como predeterminado' }).click()
  await expect(marks).toContainText('Predeterminado')
  await expect(page.getByRole('button', { name: 'Desactivar' })).toHaveCount(0)

  await page.getByRole('link', { name: 'Volver a la lista' }).click()
  await page.getByRole('link', { name: 'Baja', exact: true }).click()
  await page.getByRole('button', { name: 'Desactivar' }).click()
  await expect(marks).toContainText('Inactivo')
  await expect(page.getByRole('button', { name: 'Reactivar' })).toBeVisible()

  // A new ticket offers the active ones in the order of the catalog, with the new default chosen.
  const title = `Servidor de correo caído ${Date.now()}`
  await page.goto('/#/itdesk.ticket/new')
  const priority = page.getByLabel('Prioridad')
  await expect(priority.locator('option')).toHaveText(['Media', 'Alta', 'Inmediata', 'Crítica'])
  await expect(priority.locator('option:checked')).toHaveText('Inmediata')
  await page.getByLabel('Título').fill(title)
  await page.getByLabel('Descripción').fill('Nadie recibe correo desde las ocho.')
  await page.getByRole('button', { name: 'Guardar' }).click()
  await expect(page.locator('dl.record')).toContainText(title)
  await expect(page.locator('dl.record .tag.danger')).toHaveText('Inmediata')
  await page.getByRole('link', { name: 'Volver a la lista' }).click()
  await expect(page.getByRole('row').nth(1)).toContainText('Inmediata')
})

