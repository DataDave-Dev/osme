// SPDX-License-Identifier: LGPL-3.0-or-later
import { expect } from '@playwright/test'
import { takeTemporarySystemPassword } from './server-output.ts'
import { administrator, company, confirmReview, expectFits, raiseTicket, REQUIRED, requester, sentToServer, signIn, signOut, system, technician, test } from './support.ts'

// Runs first (files go in alphabetical order, one at a time): it is the one that does the initial
// setup on the empty database, and what follows signs in with the administrator it leaves.
test('from an empty installation to a requester who only sees their own tickets', async ({ page }) => {
  const viewer = { username: 'vera.vidal', temporary: 'Temporal-4321', password: 'Propia-8765!' }
  const administratorTicket = 'El proyector de la sala no enciende'
  const requesterTicket = 'No imprime la impresora del segundo piso'

  // An empty installation shows the entrance. The system account gets in with the temporary
  // password the server wrote to its console, and the only thing it can do is change it.
  // The icon of the tab is served by the installation, before any session.
  const icon = await page.request.get('/favicon.svg')
  expect(icon.status()).toBe(200)
  expect(icon.headers()['content-type']).toContain('image/svg+xml')

  // The entrance holds back a sign-in without a password: nothing travels, so it is no failed attempt,
  // and it marks what is missing without asterisks (decision 0033).
  const sent = sentToServer(page)
  await page.goto('/')
  await page.getByLabel('Usuario', { exact: true }).fill(system.username)
  await page.getByRole('button', { name: 'Entrar' }).click()
  await expect(page.getByLabel('Contraseña', { exact: true })).toHaveAccessibleDescription(REQUIRED)
  await expect(page.getByLabel('Contraseña', { exact: true })).toBeFocused()
  await expect(page.locator('.required-mark')).toHaveCount(0)
  expect(sent).toEqual([])

  const temporary = takeTemporarySystemPassword()
  await signIn(page, system.username, temporary)
  await expect(page.getByText('Tu contraseña es temporal. Cámbiala para continuar.')).toBeVisible()
  await page.getByLabel('Contraseña actual').fill(temporary)
  await page.getByLabel('Contraseña nueva', { exact: true }).fill(system.password)
  await page.getByLabel('Repetir contraseña nueva').fill(system.password)
  await page.getByRole('button', { name: 'Cambiar contraseña' }).click()

  // Then the initial setup, in four steps.
  await expect(page.getByRole('heading', { name: '¿Cómo se llama tu empresa?' })).toBeVisible()
  await page.getByLabel('Nombre de la empresa').fill(company)
  await page.getByRole('button', { name: 'Siguiente' }).click()
  await page.getByLabel('Nombre', { exact: true }).fill(administrator.givenName)
  // A step does not let go while something that must be filled is empty, and sends nothing.
  sent.length = 0
  await page.getByRole('button', { name: 'Siguiente' }).click()
  await expect(page.getByRole('heading', { name: '¿Quién administra?' })).toBeVisible()
  await expect(page.getByLabel('Apellido paterno')).toHaveAccessibleDescription(REQUIRED)
  await expect(page.getByLabel('Apellido paterno')).toBeFocused()
  expect(sent).toEqual([])
  await page.getByLabel('Apellido paterno').fill(administrator.firstSurname)
  await page.getByRole('button', { name: 'Siguiente' }).click()
  // On a narrow window the list of steps takes no room, and whoever does not see the screen still knows them.
  const desk = page.viewportSize()!
  const steps = page.getByRole('list', { name: 'Pasos' })
  await expect(steps).toBeVisible()
  for (const size of [{ width: 819, height: 900 }, { width: 320, height: 568 }]) {
    await page.setViewportSize(size)
    await expect(steps).toBeHidden()
    await expect(page.getByText('Paso actual: Acceso. Pasos completados: Empresa, Tu cuenta.')).toBeAttached()
    await expectFits(page, `third step of the setup, ${size.width} px`)
  }
  await page.setViewportSize(desk)
  await page.getByLabel('Usuario', { exact: true }).fill(administrator.username)
  await page.getByLabel('Contraseña', { exact: true }).fill(administrator.password)
  await page.getByLabel('Repetir contraseña').fill(administrator.password)
  await page.getByRole('button', { name: 'Siguiente' }).click()
  // The review: what was typed, and never the password.
  await expect(page.getByRole('heading', { name: 'Revisa antes de crear' })).toBeVisible()
  await expect(page.getByRole('main')).toContainText(company)
  await expect(page.getByRole('main')).toContainText(administrator.username)
  await expect(page.locator('body')).not.toContainText(administrator.password)
  await expect(page.locator('input[type="password"]')).toHaveCount(0)
  expect(await page.content()).not.toContain(administrator.password)
  const sections = page.getByRole('navigation', { name: 'Secciones' })
  await confirmReview(page, 'Crear empresa y entrar', sections.getByRole('link', { name: 'Usuarios' }))

  // The system account stays inside, named as such; it leaves, and the person signs in with what was typed.
  await signOut(page, 'Cuenta de sistema')
  await signIn(page, administrator.username, administrator.password)

  // The system account is in the list of users, and nothing can be done to it.
  await sections.getByRole('link', { name: 'Usuarios' }).click()
  const systemRow = page.getByRole('row').filter({ has: page.getByRole('link', { name: system.username, exact: true }) })
  await expect(systemRow.getByText('Cuenta de sistema')).toHaveCount(2)
  await expect(systemRow.getByRole('button')).toHaveCount(0)

  // The ticket the requester must not see later.
  await raiseTicket(page, administratorTicket, 'Se queda con la luz en naranja.')

  // A role made to measure, that sees every ticket and raises none; an account gets it further down.
  await sections.getByRole('link', { name: 'Roles' }).click()
  await page.getByRole('link', { name: 'Nuevo rol' }).click()
  await page.getByLabel('Nombre', { exact: true }).fill('Consulta de tickets')
  await page.getByRole('group', { name: 'Ticket: Ver' }).getByLabel('Todos').check()
  await page.getByRole('button', { name: 'Guardar' }).click()
  await expect(page.getByRole('heading', { name: 'Consulta de tickets' })).toBeVisible()
  await page.getByRole('link', { name: 'Volver a la lista' }).click()
  await expect(page.getByRole('link', { name: 'Consulta de tickets' })).toBeVisible()

  // An account with the factory role of requester, in four steps.
  await sections.getByRole('link', { name: 'Usuarios' }).click()
  await page.getByRole('link', { name: 'Nuevo usuario' }).click()
  await page.getByLabel('Nombre', { exact: true }).fill('Sofía')
  await page.getByLabel('Apellido paterno').fill('Solís')
  // Without the username the step stays, marks it and sends nothing.
  sent.length = 0
  await page.getByRole('button', { name: 'Siguiente' }).click()
  // The description carries the hint of the field too: the reason comes after it.
  await expect(page.getByLabel('Usuario', { exact: true })).toHaveAccessibleDescription(new RegExp(`${REQUIRED.replace('.', '\\.')}$`))
  await expect(page.getByLabel('Usuario', { exact: true })).toBeFocused()
  await expect(page.getByLabel('Solicitante')).toHaveCount(0)
  expect(sent).toEqual([])
  await page.getByLabel('Usuario', { exact: true }).fill(requester.username)
  await page.getByRole('button', { name: 'Siguiente' }).click()
  await page.getByLabel('Solicitante').check()
  await page.getByRole('button', { name: 'Siguiente' }).click()
  await page.getByLabel('Contraseña temporal').fill(requester.temporary)
  await page.getByRole('button', { name: 'Siguiente' }).click()
  await confirmReview(page, 'Crear cuenta', page.getByRole('heading', { name: 'Cuenta creada' }))

  // A second account, with the role made to measure.
  await page.getByRole('button', { name: 'Crear otra cuenta' }).click()
  await page.getByLabel('Nombre', { exact: true }).fill('Vera')
  await page.getByLabel('Apellido paterno').fill('Vidal')
  await page.getByLabel('Usuario', { exact: true }).fill(viewer.username)
  await page.getByRole('button', { name: 'Siguiente' }).click()
  await page.getByLabel('Consulta de tickets').check()
  await page.getByRole('button', { name: 'Siguiente' }).click()
  await page.getByLabel('Contraseña temporal').fill(viewer.temporary)
  await page.getByRole('button', { name: 'Siguiente' }).click()
  await confirmReview(page, 'Crear cuenta', page.getByRole('heading', { name: 'Cuenta creada' }))

  // And a technician, who attends the tickets of everyone: its journey is in language-and-phone.spec.ts.
  await page.getByRole('button', { name: 'Crear otra cuenta' }).click()
  await page.getByLabel('Nombre', { exact: true }).fill('Tomás')
  await page.getByLabel('Apellido paterno').fill('Téllez')
  await page.getByLabel('Usuario', { exact: true }).fill(technician.username)
  await page.getByRole('button', { name: 'Siguiente' }).click()
  await page.getByLabel('Técnico de sistemas').check()
  await page.getByRole('button', { name: 'Siguiente' }).click()
  await page.getByLabel('Contraseña temporal').fill(technician.temporary)
  await page.getByRole('button', { name: 'Siguiente' }).click()
  await confirmReview(page, 'Crear cuenta', page.getByRole('heading', { name: 'Cuenta creada' }))

  // Leaving is in the menu of the account, behind its name in the top bar.
  await signOut(page, `${administrator.givenName} ${administrator.firstSurname}`)

  // With the temporary password the only thing to do is change it.
  await signIn(page, requester.username, requester.temporary)
  await expect(page.getByText('Tu contraseña es temporal. Cámbiala para continuar.')).toBeVisible()
  await page.getByLabel('Contraseña actual').fill(requester.temporary)
  await page.getByLabel('Contraseña nueva', { exact: true }).fill(requester.password)
  await page.getByLabel('Repetir contraseña nueva').fill(requester.password)
  await page.getByRole('button', { name: 'Cambiar contraseña' }).click()

  // A requester has no view of the core, and sees the tickets they raise and no one else's.
  await expect(sections).toBeVisible()
  await expect(sections.getByRole('link', { name: 'Usuarios' })).toHaveCount(0)
  await raiseTicket(page, requesterTicket, 'Desde ayer no sale nada por la bandeja 2.')
  await expect(page.getByRole('row')).toHaveCount(2)
  await expect(page.getByText(administratorTicket)).toHaveCount(0)
  // Of their own ticket they see the state and nobody attending it yet, and are offered nothing to do with it
  // nor its history (change 0-3-1). What they are offered is to talk it over, with no internal note (change 0-3-3).
  await page.getByRole('link', { name: requesterTicket }).click()
  const record = page.locator('dl.record')
  await expect(record.getByText('Abierto')).toBeVisible()
  await expect(record.getByText('Asignado a')).toBeVisible()
  await expect(page.getByRole('link', { name: 'Volver a la lista' })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Editar' })).toHaveCount(0)
  for (const action of ['Iniciar', 'Tomar', 'Asignar']) await expect(page.getByRole('button', { name: action })).toHaveCount(0)
  await expect(page.getByRole('region', { name: 'Historial' })).toHaveCount(0)
  const conversation = page.getByRole('region', { name: 'Conversación' })
  await expect(conversation.getByLabel('Comentario')).toBeVisible()
  await expect(conversation.getByRole('checkbox', { name: 'Nota interna' })).toHaveCount(0)
  await expect(conversation.locator('ol.activity > li')).toHaveCount(0)
  await signOut(page, 'Sofía Solís')

  // The role made to measure sees the tickets of everyone and is not offered to raise one.
  await signIn(page, viewer.username, viewer.temporary)
  await page.getByLabel('Contraseña actual').fill(viewer.temporary)
  await page.getByLabel('Contraseña nueva', { exact: true }).fill(viewer.password)
  await page.getByLabel('Repetir contraseña nueva').fill(viewer.password)
  await page.getByRole('button', { name: 'Cambiar contraseña' }).click()
  await expect(page.getByText(administratorTicket)).toBeVisible()
  await expect(page.getByText(requesterTicket)).toBeVisible()
  await expect(page.locator('a[href="#/itdesk.ticket/new"]')).toHaveCount(0)
})

test('the entrance remembers the username only when asked, and never the password', async ({ page }) => {
  const username = page.getByLabel('Usuario', { exact: true })
  const password = page.getByLabel('Contraseña', { exact: true })
  const remember = page.getByRole('checkbox', { name: 'Recordar mi usuario' })
  const enter = page.getByRole('button', { name: 'Entrar' })
  const sections = page.getByRole('navigation', { name: 'Secciones' })
  const account = `${administrator.givenName} ${administrator.firstSurname}`
  // As text: these files are checked without the types of the browser.
  const remembered = () => page.evaluate<string | null>("localStorage.getItem('osme.username')")
  const kept = () => page.evaluate<string>('JSON.stringify([{ ...localStorage }, { ...sessionStorage }, document.cookie])')

  // The first time nothing is remembered.
  await page.goto('/')
  await expect(username).toHaveValue('')
  await expect(remember).not.toBeChecked()

  // Entering with the box ticked keeps the username as the server knows it, and only the username.
  // A refused sign-in is left to the tests of components: the server lets ten sign-ins a minute
  // through from one address, and these files together are close to that.
  await username.fill(administrator.username.toUpperCase())
  await password.fill(administrator.password)
  await remember.check()
  await enter.click()
  await expect(sections).toBeVisible()
  expect(await remembered()).toBe(administrator.username)
  expect(await kept()).not.toContain(administrator.password)

  // Leaving does not forget it: the entrance comes back with it, and the cursor in the password.
  await signOut(page, account)
  await expect(username).toHaveValue(administrator.username)
  await expect(remember).toBeChecked()
  await expect(password).toHaveValue('')
  await expect(password).toBeFocused()

  // Entering with the box unticked forgets it.
  await remember.uncheck()
  await password.fill(administrator.password)
  await enter.click()
  await expect(sections).toBeVisible()
  await signOut(page, account)
  await expect(username).toHaveValue('')
  await expect(remember).not.toBeChecked()
  expect(await remembered()).toBeNull()
})

test('a refused sign-in leaves the cursor on the control it was sent from', async ({ page }) => {
  // Answered here and not by the server: a wrong password would count for its brake.
  let refused = 0
  await page.route('**/api/session', async (route) => {
    if (route.request().method() !== 'POST') return route.continue()
    await new Promise((resolve) => setTimeout(resolve, 100))
    refused += 1
    await route.fulfill({ status: 401, json: { ok: false, data: null, error: { code: 'invalid_credentials', fields: [] } } })
  })
  await page.goto('/')
  await page.getByLabel('Usuario', { exact: true }).fill(administrator.username)
  await page.getByLabel('Contraseña', { exact: true }).fill('No-es-esta-1!')

  for (const [index, control] of [page.getByRole('button', { name: 'Entrar' }), page.getByLabel('Recordar mi usuario')].entries()) {
    await control.focus()
    await page.keyboard.press('Enter')
    await expect.poll(() => refused).toBe(index + 1)
    await expect(page.getByRole('alert')).toBeVisible()
    await expect(control).toBeFocused()
  }

  // Held down, Enter sends once: five refusals would lock the account.
  await page.getByRole('button', { name: 'Entrar' }).focus()
  await page.keyboard.down('Enter')
  await expect.poll(() => refused).toBe(3)
  await expect(page.getByRole('button', { name: 'Entrar' })).toBeVisible()
  for (let press = 0; press < 5; press++) {
    await page.keyboard.down('Enter')
    await page.waitForTimeout(150)
  }
  await page.keyboard.up('Enter')
  expect(refused).toBe(3)
})

test('the application asks nothing of any server but its own', async ({ page, baseURL, administratorState }) => {
  const asked: string[] = []
  page.on('request', (request) => asked.push(request.url()))

  await page.goto('/')
  await expect(page.getByRole('heading', { name: 'Entrar' })).toBeVisible()
  // The session every file starts from, instead of one more sign-in of the ten a minute.
  await page.context().addCookies(administratorState.cookies)
  await page.reload()
  await expect(page.getByRole('navigation', { name: 'Secciones' }).getByRole('link', { name: 'Usuarios' })).toBeVisible()
  await page.getByRole('navigation', { name: 'Secciones' }).getByRole('link', { name: 'Usuarios' }).click()
  await expect(page.getByRole('heading', { name: 'Usuarios' })).toBeVisible()

  expect(asked.length).toBeGreaterThan(0)
  expect(asked.filter((url) => !url.startsWith(baseURL!) && !url.startsWith('data:'))).toEqual([])
})

test('whoever asks without encryption gets no data', async ({ playwright, baseURL }) => {
  const plain = await playwright.request.newContext()
  // The server only speaks TLS on its one port: a plain request is cut, never answered.
  await expect(plain.get(baseURL!.replace('https://', 'http://') + '/api/session')).rejects.toThrow()
  await plain.dispose()
})
