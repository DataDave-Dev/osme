// SPDX-License-Identifier: LGPL-3.0-or-later
import { type Browser, expect, type Page } from '@playwright/test'
import { administrator, changeTemporaryPassword, expectFits, raiseTicket, requester, sentToServer, signIn, technician, test } from './support.ts'

const me = `${administrator.givenName} ${administrator.firstSurname}`
const phones = [
  { width: 320, height: 568 },
  { width: 390, height: 844 },
]
const wider = [
  { width: 768, height: 1024 },
  { width: 1440, height: 900 },
]

test.describe('before signing in', () => {
  /** The entrance as a browser that has never been here sees it. */
  async function firstVisit(browser: Browser, baseURL: string | undefined, locale: string) {
    const context = await browser.newContext({ baseURL, locale, ignoreHTTPSErrors: true })
    const page = await context.newPage()
    await page.goto('/')
    return page
  }

  test('the entrance speaks the language of the browser, and Spanish when it is neither of the two', async ({ browser, baseURL }) => {
    for (const [locale, title, language] of [['en-US', 'Sign in', 'en'], ['fr-FR', 'Entrar', 'es'], ['es-MX', 'Entrar', 'es']] as const) {
      const page = await firstVisit(browser, baseURL, locale)
      await expect(page.getByRole('heading', { name: title }), locale).toBeVisible()
      await expect(page.locator('html'), locale).toHaveAttribute('lang', language)
      await page.context().close()
    }
  })

  test('changing the language keeps what was typed, words what is missing and is remembered', async ({ page }) => {
    await page.goto('/')
    await page.getByLabel('Usuario', { exact: true }).fill('sofia.solis')
    await page.getByRole('button', { name: 'English' }).click()

    await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible()
    await expect(page.getByLabel('Username', { exact: true })).toHaveValue('sofia.solis')
    await expect(page.getByRole('button', { name: 'English' })).toHaveAttribute('aria-pressed', 'true')

    const sent = sentToServer(page)
    await page.getByRole('button', { name: 'Sign in' }).click()
    await expect(page.getByLabel('Password', { exact: true })).toHaveAccessibleDescription('This field is required.')
    expect(sent).toEqual([])

    await page.reload()
    await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible()
    await page.getByRole('button', { name: 'Español' }).click()
    await expect(page.getByRole('heading', { name: 'Entrar' })).toBeVisible()
  })

  test('the entrance fits from a small phone to a desk, in both languages', async ({ page }) => {
    await page.goto('/')
    for (const size of [...phones, ...wider]) {
      await page.setViewportSize(size)
      for (const language of ['English', 'Español']) {
        await page.getByRole('button', { name: language }).click()
        await expectFits(page, `entrance, ${language}, ${size.width} px`)
      }
    }
  })
})

// One sign-in for the two widths: the server lets ten a minute through from one address. The entrance
// is measured at both in the test above.
test('a technician signs in from a phone and attends a ticket from start to end', async ({ page }) => {
  test.slow()
  await page.setViewportSize(phones[0])
  await signIn(page, technician.username, technician.temporary)
  await expect(page.getByLabel('Contraseña actual')).toBeVisible()
  await expectFits(page, 'changing the temporary password')
  await changeTemporaryPassword(page, technician.temporary, technician.password)
  await expect(page.getByRole('heading', { name: 'Tickets' })).toBeVisible()

  for (const size of phones) {
    // With a word longer than the screen, as an address or a path pasted from elsewhere.
    const title = `Sin señal en ${'almacén'.repeat(10)} ${Date.now()}`
    const record = page.locator('dl.record')
    const fits = (where: string) => expectFits(page, `${where}, ${size.width} px`)
    await page.setViewportSize(size)

    await page.goto('/#/itdesk.ticket/new')
    await expect(page.getByLabel('Título')).toBeVisible()
    await fits('new ticket')
    await raiseTicket(page, title, 'El teléfono no agarra la red de la bodega desde el lunes.')
    await fits('list')
    await page.getByRole('link', { name: title }).click()
    await expect(record).toContainText(title)
    await fits('detail')

    await page.getByRole('button', { name: 'Tomar' }).click()
    await expect(record.getByText(technician.name)).toBeVisible()
    await page.getByRole('button', { name: 'Iniciar' }).click()
    await expect(record.getByText('En proceso')).toBeVisible()
    const conversation = page.getByRole('region', { name: 'Conversación' })
    await conversation.getByLabel('Comentario').fill('Voy para allá con otra antena.')
    await conversation.getByRole('button', { name: 'Comentar' }).click()
    await expect(conversation.locator('ol.activity > li').first()).toContainText('Voy para allá con otra antena.')
    await fits('conversation')

    await page.getByRole('button', { name: 'Resolver' }).click()
    await page.getByLabel('Solución').fill('Se cambió la antena.')
    await fits('solution')
    await page.getByRole('button', { name: 'Resolver' }).click()
    await expect(record.getByText('Resuelto')).toBeVisible()
    await expect(page.getByRole('button', { name: 'Cerrar', exact: true })).toBeVisible()
    await fits('resolved ticket')
    await page.getByRole('button', { name: 'Cerrar', exact: true }).click()
    await expect(record.getByText('Cerrado')).toBeVisible()
    await fits('closed ticket')
  }

  // The drawer has only what the account may see.
  await page.locator('.app-header button[aria-controls="sidebar"]').click()
  await expect(page.locator('#sidebar').getByRole('link', { name: 'Tickets' })).toBeVisible()
  for (const closed of ['Usuarios', 'Roles', 'Ajustes de acceso', 'Bitácora']) await expect(page.locator('#sidebar').getByRole('link', { name: closed })).toHaveCount(0)
})

test.describe('with a session', () => {
  test.use({ storageState: ({ administratorState }, provide) => provide(administratorState) })

  test.beforeEach(async ({ page }) => {
    await page.goto('/')
    // Once inside, the application takes itself to its first screen: wait for that before going anywhere.
    await expect(page).toHaveURL(/#\/itdesk\.ticket$/)
  })

  test('the language changes from the menu of the account, everywhere but in what people wrote', async ({ page }) => {
    const title = `No enciende el proyector ${Date.now()}`
    await raiseTicket(page, title, 'Se queda con la luz en naranja.')
    await page.getByRole('link', { name: title }).click()
    const conversation = page.getByRole('region', { name: /^(Conversación|Conversation)$/ })
    await conversation.getByLabel('Comentario').fill('Ya probé con otro cable.')
    await conversation.getByRole('button', { name: 'Comentar' }).click()
    await expect(conversation.locator('ol.activity > li').first()).toContainText('Ya probé con otro cable.')
    await page.getByRole('link', { name: 'Volver a la lista' }).click()

    await page.getByRole('button', { name: me }).click()
    await page.getByRole('group', { name: 'Idioma' }).getByRole('button', { name: 'English' }).click()

    // The core, the module with its factory values, and the state of the ticket.
    const sections = page.getByRole('navigation', { name: 'Sections' })
    await expect(sections.getByRole('button', { name: 'IT Desk' })).toBeVisible()
    await expect(sections.getByRole('link', { name: 'Change log' })).toBeVisible()
    const row = page.getByRole('row').filter({ hasText: title })
    await expect(row).toContainText('Open')
    await expect(row).toContainText('Medium')
    await sections.getByRole('link', { name: 'Priorities' }).click()
    await expect(page.getByRole('row').locator('td:first-child a')).toHaveText(['Low', 'Medium', 'High', 'Critical'])

    // What people wrote stays as it was written, among labels and actions in English.
    await sections.getByRole('link', { name: 'Tickets' }).click()
    await page.getByRole('link', { name: title }).click()
    const record = page.locator('dl.record')
    await expect(record).toContainText(title)
    await expect(record).toContainText('Se queda con la luz en naranja.')
    await expect(record).toContainText('Description')
    await expect(page.getByRole('button', { name: 'Start' })).toBeVisible()
    await expect(conversation.locator('ol.activity > li').first()).toContainText('Ya probé con otro cable.')
    await expect(conversation.getByRole('button', { name: 'Comment', exact: true })).toBeVisible()

    // What the interface holds back and what the server refuses are both said in English.
    await page.goto('/#/itdesk.ticket/new')
    await page.getByRole('button', { name: 'Save' }).click()
    await expect(page.getByLabel('Title')).toHaveAccessibleDescription('This field is required.')
    await page.goto('/#/itdesk.priority/new')
    await page.getByLabel('Name').fill('Alta')
    await page.getByRole('button', { name: 'Save' }).click()
    // The whole sentence: no code of the server in it, nor a word in Spanish.
    await expect(page.getByLabel('Name')).toHaveAccessibleDescription('A value with that name already exists.')
    await expect(page.getByRole('alert')).toHaveText(['There are fields to fix.'])

    // The browser remembers it, with the session still open; the export follows it.
    await page.reload()
    await expect(sections).toBeVisible()
    await sections.getByRole('link', { name: 'Change log' }).click()
    const csv = await page.request.get((await page.getByRole('link', { name: 'Export CSV' }).getAttribute('href'))!)
    expect(csv.headers()['content-disposition']).toContain('change-log')
    await page.getByRole('button', { name: me }).click()
    await page.getByRole('group', { name: 'Language' }).getByRole('button', { name: 'Español' }).click()
    await expect(page.getByRole('heading', { name: 'Bitácora' })).toBeVisible()
  })

  test('with the keyboard alone, a menu closes when it is left and a refused save keeps the cursor', async ({ page }) => {
    const sections = page.getByRole('navigation', { name: 'Secciones' })
    await page.getByRole('button', { name: me }).click()
    await expect(page.getByRole('menu', { name: 'Cuenta' })).toBeVisible()
    await page.keyboard.press('Shift+Tab')
    await expect(page.getByRole('menu', { name: 'Cuenta' })).toBeHidden()
    await expect(page.getByRole('searchbox', { name: 'Buscar opción' })).toBeFocused()

    await sections.getByRole('link', { name: 'Usuarios' }).click()
    const more = page.getByRole('button', { name: `Más acciones de ${requester.name}` })
    await more.click()
    const deactivate = page.getByRole('button', { name: 'Desactivar cuenta' })
    await deactivate.focus()
    await page.keyboard.press('Tab')
    await expect(deactivate).toBeHidden()
    await expect(more).not.toBeFocused()
    expect(await page.evaluate<boolean>('document.activeElement !== document.body')).toBe(true)

    // Answered here, so that no setting changes for the tests that follow.
    await page.route('**/api/settings/access', async (route) => {
      if (route.request().method() !== 'PATCH') return route.continue()
      await new Promise((resolve) => setTimeout(resolve, 100))
      await route.fulfill({ status: 500, json: { ok: false, data: null, error: { code: 'internal', fields: [] } } })
    })
    await sections.getByRole('link', { name: 'Ajustes de acceso' }).click()
    const save = page.getByRole('button', { name: 'Guardar' })
    await save.focus()
    await page.keyboard.press('Enter')
    await expect(page.getByRole('alert')).toHaveText('No se pudo guardar. Inténtalo de nuevo.')
    await expect(save).toBeFocused()
  })

  test('on a phone the navigation is a drawer that searches, closes and gives the cursor back', async ({ page }) => {
    await page.setViewportSize(phones[1])
    const drawer = page.locator('#sidebar')
    const opener = page.locator('.app-header button[aria-controls="sidebar"]')
    await expect(drawer).toBeHidden()

    // The keyboard closes it and gets the cursor back where it was.
    await opener.click()
    await expect(drawer.getByRole('searchbox', { name: 'Buscar opción' })).toBeFocused()
    await expect(drawer.getByRole('link')).toHaveText(['Tickets', 'Prioridades', 'Usuarios', 'Roles', 'Ajustes de acceso', 'Bitácora'])
    await expectFits(page, 'drawer')
    // The keyboard goes round what is in it and never reaches the screen under it, which does not scroll either.
    const focused = () => page.evaluate<boolean>("document.activeElement === document.body || document.querySelector('#sidebar').contains(document.activeElement)")
    for (let i = 0; i < 14; i++) {
      await page.keyboard.press('Tab')
      expect(await focused(), `Tab ${i + 1} in the drawer`).toBe(true)
    }
    await page.mouse.move(phones[1].width - 10, 400)
    await page.mouse.wheel(0, 600)
    expect(await page.evaluate<number>('scrollY')).toBe(0)
    await page.keyboard.press('Escape')
    await expect(drawer).toBeHidden()
    await expect(opener).toBeFocused()

    // A touch outside closes it too.
    await opener.click()
    await expect(drawer).toBeVisible()
    await page.mouse.click(phones[1].width - 10, 400)
    await expect(drawer).toBeHidden()

    // So does going back, which stays on the screen; what was searched does not wait for the next time.
    await opener.click()
    await drawer.getByRole('searchbox', { name: 'Buscar opción' }).fill('rol')
    await page.goBack()
    await expect(drawer).toBeHidden()
    await expect(page).toHaveURL(/#\/itdesk\.ticket$/)
    await expect(opener).toBeFocused()

    // It finds an option, goes to it and gets out of the way.
    await opener.click()
    await expect(drawer.getByRole('searchbox', { name: 'Buscar opción' })).toHaveValue('')
    await drawer.getByRole('searchbox', { name: 'Buscar opción' }).fill('usu')
    await expect(drawer.getByRole('link')).toHaveText(['Usuarios'])
    await drawer.getByRole('link', { name: 'Usuarios' }).click()
    await expect(page.getByRole('heading', { name: 'Usuarios' })).toBeVisible()
    await expect(drawer).toBeHidden()

    // Loaded again with it open it is closed, and going back leads to the screen of before at the first try.
    await opener.click()
    await expect(drawer).toBeVisible()
    await page.reload()
    await expect(page.getByRole('heading', { name: 'Usuarios' })).toBeVisible()
    await expect(drawer).toBeHidden()
    await page.goBack()
    await expect(page.getByRole('heading', { name: 'Tickets' })).toBeVisible()

    // Without its name in sight, the button of the account still says whose it is.
    await page.getByRole('button', { name: me }).click()
    await expect(page.getByRole('menuitem', { name: 'Salir' })).toBeVisible()
    await expectFits(page, 'menu of the account')
  })

  /** What the browser draws before each cell of the first record after its title: the label of its column. */
  const labelsOf = (page: Page) =>
    page.evaluate<string[]>(`[...document.querySelector('tbody tr').querySelectorAll('td:not(:first-child)')].map((cell) => getComputedStyle(cell, '::before').content)`)

  test('every screen fits, with its lists as cards with labels on a phone and as tables from there on', async ({ page }) => {
    const lists = [
      ['itdesk.ticket', 'Tickets'],
      ['itdesk.priority', 'Prioridades'],
      ['users', 'Usuarios'],
      ['roles', 'Roles'],
      ['change-log', 'Bitácora'],
    ]
    for (const size of [...phones, ...wider]) {
      await page.setViewportSize(size)
      for (const [path, heading] of lists) {
        await page.goto(`/#/${path}`)
        await expect(page.getByRole('heading', { name: heading, exact: true })).toBeVisible()
        await expect(page.locator('tbody tr').first()).toBeVisible()
        const columns = await page.locator('thead th').allTextContents()
        if (size.width < 768) {
          await expect(page.locator('thead')).toBeHidden()
          expect(await labelsOf(page), `${path}, ${size.width} px`).toEqual(columns.slice(1).map((column) => `"${column}"`))
        } else {
          await expect(page.locator('thead')).toBeVisible()
          expect(new Set(await labelsOf(page)), `${path}, ${size.width} px`).toEqual(new Set(['none']))
          // The sidebar goes at the left of the screen, never above it.
          const bar = (await page.locator('.sidebar').boundingBox())!
          const screen = (await page.locator('main').boundingBox())!
          expect(bar.x + bar.width, `sidebar of ${path}, ${size.width} px`).toBeLessThanOrEqual(screen.x + 1)
          expect(screen.y, `screen of ${path}, ${size.width} px`).toBeLessThanOrEqual(bar.y + 1)
        }
        await expectFits(page, `${path}, ${size.width} px`)
        // The top bar is one row, and the name of the screen takes the room of its text.
        expect((await page.locator('.app-header').boundingBox())!.height, `top bar of ${path}, ${size.width} px`).toBeLessThanOrEqual(60)
        expect((await page.locator('.screen-header .titles').boundingBox())!.height, `title of ${path}, ${size.width} px`).toBeLessThanOrEqual(90)
      }

      // What the row of an account opens fits as well, up to the question before turning it off.
      await page.goto('/#/users')
      // In sight before it is opened, and then by the keyboard: scrolling the page closes what it opens.
      const more = page.getByRole('button', { name: 'Más acciones de Tomás Téllez' })
      await more.scrollIntoViewIfNeeded()
      await more.click()
      await expectFits(page, `more of an account, ${size.width} px`)
      await page.getByRole('button', { name: 'Desactivar' }).press('Enter')
      await expect(page.getByRole('group', { name: /Tomás Téllez/ })).toBeVisible()
      await expectFits(page, `turning an account off, ${size.width} px`)

      for (const [path, heading] of [['access-settings', 'Ajustes de acceso'], ['roles/new', 'Nuevo rol'], ['users/new', 'Nuevo usuario'], ['itdesk.priority/new', 'Prioridad']]) {
        await page.goto(`/#/${path}`)
        await expect(page.getByRole('heading', { name: new RegExp(heading) }).first()).toBeVisible()
        await expectFits(page, `${path}, ${size.width} px`)
      }
    }
  })

  // It leaves the catalog as it found it: ticket.spec.ts comes later and reads its order.
  test('a catalog is put in order from a small phone, with the cursor kept and the move said', async ({ page }) => {
    await page.setViewportSize(phones[0])
    await page.goto('/#/itdesk.priority')
    const names = page.locator('tbody td:first-child a')
    await expect(names).toHaveText(['Baja', 'Media', 'Alta', 'Crítica'])

    await page.getByRole('button', { name: 'Subir Media' }).click()
    await expect(names).toHaveText(['Media', 'Baja', 'Alta', 'Crítica'])
    await expect(page.getByText('Media subió al lugar 1.')).toBeAttached()
    // First of all, it has nowhere to go up to: the cursor goes to the button it has left.
    await expect(page.getByRole('button', { name: 'Bajar Media' })).toBeFocused()
    await page.getByRole('button', { name: 'Bajar Media' }).click()
    await expect(names).toHaveText(['Baja', 'Media', 'Alta', 'Crítica'])
    await expect(page.getByRole('button', { name: 'Bajar Media' })).toBeFocused()
  })

  test('from a small phone an administrator filters and exports the change log, and edits a value and a role', async ({ page }) => {
    await page.setViewportSize(phones[0])
    const fits = (where: string) => expectFits(page, `${where}, ${phones[0].width} px`)

    await page.goto('/#/change-log')
    await page.getByLabel('Documento').selectOption({ label: 'Prioridad' })
    await expect(page.locator('tbody td[data-label="Documento"]').first()).toHaveText('Prioridad')
    await expect(page.locator('tbody td[data-label="Documento"]').filter({ hasText: 'Ticket' })).toHaveCount(0)
    await fits('change log filtered by document')
    const saving = page.waitForEvent('download')
    await page.getByRole('link', { name: 'Exportar CSV' }).click()
    expect((await saving).suggestedFilename()).toMatch(/^bitacora-.*\.csv$/)

    // A value is edited and left as it was: ticket.spec.ts reads the catalog later.
    await page.goto('/#/itdesk.priority')
    await page.getByRole('link', { name: 'Crítica' }).click()
    await page.getByRole('link', { name: 'Editar' }).click()
    for (const name of ['Urgente', 'Crítica']) {
      await page.getByLabel('Nombre').fill(name)
      await fits('editing a value')
      await page.getByRole('button', { name: 'Guardar' }).click()
      await expect(page.locator('dl.record')).toContainText(name)
      await fits('value')
      if (name === 'Urgente') await page.getByRole('link', { name: 'Editar' }).click()
    }

    await page.goto('/#/roles')
    await page.getByRole('link', { name: 'Consulta de tickets' }).click()
    const history = page.getByRole('checkbox', { name: /^Ticket: Ver el historial|^Ticket: .*historial/i })
    await history.check()
    await fits('editing a role')
    await page.getByRole('button', { name: 'Guardar' }).click()
    await expect(page.getByRole('status')).toBeVisible()
    await page.reload()
    await expect(history).toBeChecked()
  })

  test('the calendar of a date fits wherever its field is, and is used by touch and by keyboard', async ({ page }) => {
    await page.goto('/#/change-log')
    const calendar = page.getByRole('dialog', { name: 'Hasta' })
    const opener = page.getByRole('button', { name: /Hasta/ })
    for (const width of [320, 390, 768, 780, 796, 1024, 1440]) {
      await page.setViewportSize({ width, height: 900 })
      for (const end of ['Desde', 'Hasta']) {
        await page.getByRole('button', { name: new RegExp(end) }).click()
        await expect(page.getByRole('dialog', { name: end })).toBeVisible()
        await expectFits(page, `calendar of ${end}, ${width} px`)
        await page.keyboard.press('Escape')
        await expect(page.getByRole('dialog', { name: end })).toBeHidden()
      }
    }

    await opener.click()
    const today = calendar.locator('[aria-current="date"]')
    await expect(today).toBeFocused()
    await page.keyboard.press('PageDown')
    await page.keyboard.press('Home')
    await page.keyboard.press('Enter')
    await expect(calendar).toBeHidden()
    await expect(opener).toBeFocused()
    await expect(page.getByLabel('Hasta', { exact: true })).toHaveValue(/^\d{2}\/\d{2}\/\d{4}$/)
  })
})
