// SPDX-License-Identifier: LGPL-3.0-or-later
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { StrictMode } from 'react'
import { afterEach, beforeEach, describe, expect, test, vi } from 'vitest'
import App from './App'
import { account, frame, grants, ok, record, request, sampleModule, serve, signedOut } from './test-helpers'

const LIST = 'GET /api/docs/sample.request'
const DESCRIPTION = 'GET /api/meta/sample.request'
const screens = { [DESCRIPTION]: ok(request), [LIST]: ok([record('1', 'Only')]) }

function open(hash: string) {
  window.location.hash = hash
  render(<App />)
}

const sidebar = () => screen.getByRole('navigation', { name: 'Secciones' })
const options = () => within(sidebar()).getAllByRole('link').map((link) => link.textContent)

/** Opens what can be done with the own account, from its name in the top bar. */
async function openAccount() {
  await userEvent.click(screen.getByRole('button', { name: 'Ana Admin' }))
  return screen.getByRole('menu', { name: 'Cuenta' })
}

test('an administrator gets every option, grouped by the module that brings it', async () => {
  serve({ ...frame(), ...screens })
  open('#/sample.request')

  await screen.findByRole('cell', { name: 'Only' })

  expect(within(sidebar()).getAllByRole('button').map((button) => button.textContent)).toEqual(['Sample module', 'Acceso'])
  expect(options()).toEqual(['Request', 'Usuarios', 'Roles', 'Ajustes de acceso'])
  expect(within(sidebar()).getByRole('link', { name: 'Request' })).toHaveAttribute('aria-current', 'page')
  expect(screen.getByRole('banner')).toHaveTextContent('Acme')
  // The company is said once, in the top bar; the breadcrumbs start at the module.
  expect(screen.getByRole('navigation', { name: 'Migas de pan' })).toHaveTextContent(/^Sample module›Request$/)
})

test('the name of the account opens its menu: who it is, changing the password and leaving', async () => {
  serve({ ...frame(), ...screens })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })

  expect(screen.queryByRole('menu')).not.toBeInTheDocument()
  expect(screen.queryByRole('menuitem', { name: 'Salir' })).not.toBeInTheDocument()
  const button = screen.getByRole('button', { name: 'Ana Admin' })
  expect(button).toHaveAttribute('aria-expanded', 'false')

  const menu = await openAccount()

  expect(button).toHaveAttribute('aria-expanded', 'true')
  // Who it is goes next to the menu, not in it: a menu holds only what can be chosen.
  expect(menu.parentElement).toHaveTextContent('Ana Adminadmin')
  expect([...menu.children].map((child) => child.getAttribute('role'))).toEqual(['menuitem', 'menuitem'])
  expect(within(menu).getByRole('menuitem', { name: 'Cambiar contraseña' })).toHaveAttribute('href', '#/password')
  expect(within(menu).getByRole('menuitem', { name: 'Salir' })).toBeInTheDocument()

  await userEvent.keyboard('{Escape}')
  expect(screen.queryByRole('menu')).not.toBeInTheDocument()
  expect(button).toHaveFocus()

  await openAccount()
  await userEvent.click(screen.getByRole('cell', { name: 'Only' }))
  expect(screen.queryByRole('menu')).not.toBeInTheDocument()
})

test('a document goes by its plural and its icon where the module declares them, and says what it is for', async () => {
  serve({
    ...frame(),
    'GET /api/meta': ok([{ key: request.key, label: request.label, package: request.package, pluralLabel: 'Requests', icon: 'ticket' }]),
    [DESCRIPTION]: ok({ ...request, pluralLabel: 'Requests', description: 'What people asked for.', icon: 'ticket' }),
    [LIST]: ok([record('1', 'Only')]),
  })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })

  expect(options()).toEqual(['Requests', 'Usuarios', 'Roles', 'Ajustes de acceso'])
  expect(screen.getByRole('heading', { name: 'Requests' })).toBeInTheDocument()
  expect(screen.getByText('What people asked for.')).toBeInTheDocument()
  expect(screen.getByRole('navigation', { name: 'Migas de pan' })).toHaveTextContent(/^Sample module›Requests$/)
  // Every option of the sidebar carries an icon, and none of them is read out.
  for (const link of within(sidebar()).getAllByRole('link')) expect(link.querySelector('svg')).toHaveAttribute('aria-hidden', 'true')
})

test('a document that declares none of that keeps its name, without a line under the title', async () => {
  serve({ ...frame(), ...screens })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })

  expect(screen.getByRole('heading', { level: 1, name: 'Request' })).toBeInTheDocument()
  expect(document.querySelector('.screen-header .lead')).toBeNull()
  expect(within(sidebar()).getByRole('link', { name: 'Request' }).querySelector('svg')).toHaveClass('lucide-file-text')
})

test('an account that only sees a document gets that option and is not offered to create', async () => {
  serve({ ...frame(account({ isAdministrator: false, roles: [{ id: 'r1', name: 'Reader' }], permissions: grants('sample.request.read') })), ...screens })
  open('#/sample.request')

  await screen.findByRole('cell', { name: 'Only' })

  expect(options()).toEqual(['Request'])
  expect(within(sidebar()).queryByRole('button', { name: 'Acceso' })).not.toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'Nuevo' })).not.toBeInTheDocument()
})

test('an option of the core shows only to whoever has its view', async () => {
  const state = account({ isAdministrator: false, roles: [{ id: 'r1', name: 'Keeper' }], permissions: grants('sample.request.read', 'core.users') })
  serve({ ...frame(state), ...screens })
  open('#/sample.request')

  await screen.findByRole('cell', { name: 'Only' })

  expect(options()).toEqual(['Request', 'Usuarios'])
  expect(within(sidebar()).getAllByRole('button').map((button) => button.textContent)).toEqual(['Sample module', 'Acceso'])
})

test('a module with nothing the account can see does not show its group', async () => {
  const state = account({ isAdministrator: false, roles: [{ id: 'r1', name: 'Keeper' }], permissions: grants('core.users') })
  serve({ ...frame(state), 'GET /api/meta': ok([]), 'GET /api/users': ok([]) })
  open('#/users')

  await screen.findByRole('heading', { name: 'Usuarios' })

  expect(options()).toEqual(['Usuarios'])
  expect(within(sidebar()).getAllByRole('button').map((button) => button.textContent)).toEqual(['Acceso'])
})

test('an account without roles gets in and is told it has nothing assigned', async () => {
  serve({
    'GET /api/session': ok(account({ isAdministrator: false, roles: [], permissions: [] })),
    'GET /api/meta': ok([]),
    'GET /api/packages': ok([sampleModule]),
  })
  open('')

  expect(await screen.findByText(/no tiene nada asignado/)).toBeInTheDocument()
  expect(within(sidebar()).queryAllByRole('link')).toEqual([])
  expect(within(await openAccount()).getByRole('menuitem', { name: 'Salir' })).toBeInTheDocument()
})

test('a group folds and unfolds, and the browser remembers it', async () => {
  serve({ ...frame(), ...screens })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })

  const group = within(sidebar()).getByRole('button', { name: 'Acceso' })
  expect(group).toHaveAttribute('aria-expanded', 'true')
  await userEvent.click(group)

  expect(group).toHaveAttribute('aria-expanded', 'false')
  expect(options()).toEqual(['Request'])
  expect(JSON.parse(window.localStorage.getItem('osme.sidebar')!)).toEqual({ folded: ['core'], hidden: false })

  group.focus()
  await userEvent.keyboard('{Enter}')
  expect(options()).toEqual(['Request', 'Usuarios', 'Roles', 'Ajustes de acceso'])
})

test('the group of the screen in sight is open even if it was left folded', async () => {
  window.localStorage.setItem('osme.sidebar', JSON.stringify({ folded: ['sample', 'core'], hidden: false }))
  serve({ ...frame(), ...screens })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })

  expect(within(sidebar()).getByRole('button', { name: 'Sample module' })).toHaveAttribute('aria-expanded', 'true')
  expect(within(sidebar()).getByRole('button', { name: 'Acceso' })).toHaveAttribute('aria-expanded', 'false')
  expect(options()).toEqual(['Request'])
})

test('the search leaves in sight only the options that match, whatever the case and the accents', async () => {
  serve({ ...frame(), ...screens })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })
  // The search lives in the top bar and filters the options of the sidebar.
  const search = within(screen.getByRole('banner')).getByRole('searchbox', { name: 'Buscar opción' })

  await userEvent.type(search, 'USU')
  expect(options()).toEqual(['Usuarios'])
  expect(within(sidebar()).getAllByRole('button').map((button) => button.textContent)).toEqual(['Acceso'])

  await userEvent.clear(search)
  await userEvent.type(search, 'zzz')
  expect(within(sidebar()).getByRole('status')).toHaveTextContent('Ninguna opción coincide.')
  expect(within(sidebar()).queryAllByRole('link')).toEqual([])

  await userEvent.clear(search)
  expect(options()).toEqual(['Request', 'Usuarios', 'Roles', 'Ajustes de acceso'])
})

test('the sidebar hides and comes back with its button, and the browser remembers it', async () => {
  serve({ ...frame(), ...screens })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })

  await userEvent.click(screen.getByRole('button', { name: 'Ocultar el menú' }))

  expect(screen.queryByRole('navigation', { name: 'Secciones' })).not.toBeInTheDocument()
  // It stays in the page to slide out and back, but nothing in it can be reached: neither by a screen reader nor by the keyboard.
  expect(document.getElementById('sidebar')).toHaveAttribute('aria-hidden', 'true')
  expect(document.getElementById('sidebar')).toHaveAttribute('inert')
  expect(screen.queryByRole('link', { name: 'Usuarios' })).not.toBeInTheDocument()
  expect(JSON.parse(window.localStorage.getItem('osme.sidebar')!).hidden).toBe(true)
  expect(screen.getByRole('cell', { name: 'Only' })).toBeInTheDocument()

  // Searching brings the sidebar in sight while there is something typed, without changing what is remembered.
  const search = screen.getByRole('searchbox', { name: 'Buscar opción' })
  await userEvent.type(search, 'rol')
  expect(options()).toEqual(['Roles'])
  expect(JSON.parse(window.localStorage.getItem('osme.sidebar')!).hidden).toBe(true)
  // Its button says what is in sight, not what is remembered.
  expect(screen.getByRole('button', { name: 'Ocultar el menú' })).toHaveAttribute('aria-expanded', 'true')
  await userEvent.clear(search)
  expect(screen.queryByRole('navigation', { name: 'Secciones' })).not.toBeInTheDocument()

  await userEvent.click(screen.getByRole('button', { name: 'Mostrar el menú' }))
  expect(sidebar()).toBeInTheDocument()
})

test('the header carries the logo and the name of the module in sight, and the logo of OSME on the screens of the core', async () => {
  serve({
    ...frame(account(), [{ ...sampleModule, hasLogo: true }]),
    ...screens,
    'GET /api/settings/access': ok({ allowMultipleSessions: true }),
  })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })

  const header = screen.getByRole('banner')
  expect(within(header).getByRole('img')).toHaveAttribute('src', '/api/packages/sample/logo-dark')
  expect(within(header).getByRole('img')).toHaveAccessibleName('Sample module')
  expect(header).toHaveTextContent('Sample module')
  expect(header).toHaveTextContent('Acme')

  await userEvent.click(within(sidebar()).getByRole('link', { name: 'Ajustes de acceso' }))
  await screen.findByRole('heading', { name: 'Ajustes de acceso' })

  expect(within(header).getByRole('img')).toHaveAccessibleName('OSME')
  expect(within(header).getByRole('img')).not.toHaveAttribute('src', expect.stringContaining('/api/packages'))
  expect(header).not.toHaveTextContent('Sample module')
})

test('a module without a logo shows the one of OSME', async () => {
  serve({ ...frame(), ...screens })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })

  expect(within(screen.getByRole('banner')).getByRole('img')).toHaveAccessibleName('OSME')
})

test('an address that cannot be read says so instead of leaving the screen blank', async () => {
  serve({ ...frame(), ...screens })
  open('#/%E0%A4%A')

  expect(await screen.findByRole('alert')).toHaveTextContent('No se encontró')
  expect(screen.getByRole('navigation', { name: 'Secciones' })).toBeInTheDocument()
})

test('a screen of the core is closed to whoever lacks its view', async () => {
  serve({ ...frame(account({ isAdministrator: false, roles: [{ id: 'r1', name: 'Reader' }], permissions: grants('sample.request.read') })), ...screens })
  open('#/users')

  expect(await screen.findByRole('alert')).toHaveTextContent('No se encontró')
  expect(screen.getByRole('alert')).toHaveClass('screen-message', 'warning')
})

test('leaving goes to the sign-in screen', async () => {
  const fetchMock = serve({ ...frame(), ...screens, 'DELETE /api/session': ok(signedOut) })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })

  await userEvent.click(within(await openAccount()).getByRole('menuitem', { name: 'Salir' }))

  expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeInTheDocument()
  expect(screen.queryByRole('navigation', { name: 'Secciones' })).not.toBeInTheDocument()
  expect(fetchMock.mock.calls.some(([url, init]) => url === '/api/session' && init?.method === 'DELETE')).toBe(true)
})

test('leaving forgets the screen that was open, so whoever signs in next lands on their own first one', async () => {
  serve({ ...frame(), 'GET /api/users': ok([]), 'DELETE /api/session': ok(signedOut) })
  open('#/users')
  await screen.findByRole('heading', { name: 'Usuarios' })

  await userEvent.click(within(await openAccount()).getByRole('menuitem', { name: 'Salir' }))
  await screen.findByRole('heading', { name: 'Entrar' })
  expect(window.location.hash).toBe('')

  // An account that only reads requests comes in next: its screen, not the one of who left.
  const reader = account({ isAdministrator: false, roles: [{ id: 'r1', name: 'Reader' }], permissions: grants('sample.request.read') })
  serve({ ...frame(reader), ...screens, 'POST /api/session': ok(reader) })
  await userEvent.type(screen.getByLabelText('Usuario'), 'reader')
  await userEvent.type(screen.getByLabelText('Contraseña'), 'Abcdef1!{Enter}')

  expect(await screen.findByRole('cell', { name: 'Only' })).toBeInTheDocument()
  expect(screen.queryByText(/No se encontró/)).not.toBeInTheDocument()
})

test('inside a record the breadcrumbs lead back to its list, which is no longer the page in sight', async () => {
  serve({ ...frame(), ...screens, 'GET /api/docs/sample.request/1': ok(record('1', 'Only')) })
  open('#/sample.request/1')
  await screen.findByRole('link', { name: 'Volver a la lista' })

  const crumbs = screen.getByRole('navigation', { name: 'Migas de pan' })
  expect(within(crumbs).getByRole('link', { name: 'Request' })).toHaveAttribute('href', '#/sample.request')
  expect(crumbs.querySelector('[aria-current]')).toBeNull()
})

test.each(['#/users/no-such-account', '#/roles/no-such-role'])('%s, which does not exist, says so in the middle of the screen', async (hash) => {
  serve({ ...frame(), ...screens, 'GET /api/users': ok([]), 'GET /api/roles': ok([]), 'GET /api/users/roles': ok([]), 'GET /api/permissions': ok([]) })
  open(hash)

  const alert = await screen.findByRole('alert')
  expect(alert).toHaveTextContent('No se encontró')
  expect(alert).toHaveClass('screen-message', 'warning')
})

test('while searching, the button of the sidebar does what it says: it empties the search and leaves the sidebar hidden', async () => {
  serve({ ...frame(), ...screens })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })
  const search = screen.getByRole('searchbox', { name: 'Buscar opción' })

  // Shown and searching: the click hides it, and it stays hidden once nothing is typed.
  await userEvent.type(search, 'rol')
  await userEvent.click(screen.getByRole('button', { name: 'Ocultar el menú' }))
  expect(search).toHaveValue('')
  // The cursor stays on the button, which now offers to bring the sidebar back.
  expect(screen.getByRole('button', { name: 'Mostrar el menú' })).toHaveFocus()
  expect(screen.queryByRole('navigation', { name: 'Secciones' })).not.toBeInTheDocument()
  expect(JSON.parse(window.localStorage.getItem('osme.sidebar')!).hidden).toBe(true)

  // Hidden and brought back by the search: the click hides it again, it does not turn what is remembered around.
  await userEvent.type(search, 'rol')
  expect(options()).toEqual(['Roles'])
  await userEvent.click(screen.getByRole('button', { name: 'Ocultar el menú' }))
  expect(search).toHaveValue('')
  // The cursor stays on the button, which now offers to bring the sidebar back.
  expect(screen.getByRole('button', { name: 'Mostrar el menú' })).toHaveFocus()
  expect(screen.queryByRole('navigation', { name: 'Secciones' })).not.toBeInTheDocument()
  expect(JSON.parse(window.localStorage.getItem('osme.sidebar')!).hidden).toBe(true)
  expect(screen.getByRole('button', { name: 'Mostrar el menú' })).toHaveAttribute('aria-expanded', 'false')
})

test.each(['#/access-settings/anything', '#/access-settings/new'])('%s is no record: the option stays the page in sight, without a link to itself', async (hash) => {
  serve({ ...frame(), ...screens, 'GET /api/settings/access': ok({ allowMultipleSessions: true }) })
  open(hash)
  await screen.findByRole('heading', { name: 'Ajustes de acceso' })

  const crumbs = screen.getByRole('navigation', { name: 'Migas de pan' })
  expect(within(crumbs).queryByRole('link')).toBeNull()
  expect(within(crumbs).getByText('Ajustes de acceso')).toHaveAttribute('aria-current', 'page')
  expect(crumbs.querySelectorAll('[aria-current]')).toHaveLength(1)
})

// ---- The catalogs of a module (change 0-3-2, decision 10) ----

const kinds = { key: 'sample.kind', label: 'Kind', pluralLabel: 'Kinds', package: 'sample', isCatalog: true }
const work = { key: request.key, label: request.label, package: request.package }

test('the catalogs of a module go under their own title, after its documents', async () => {
  serve({ ...frame(), 'GET /api/meta': ok([kinds, work]), ...screens })
  open('#/sample.request')

  await screen.findByRole('cell', { name: 'Only' })

  expect(options()).toEqual(['Request', 'Kinds', 'Usuarios', 'Roles', 'Ajustes de acceso'])
  const catalogs = within(sidebar()).getByRole('list', { name: 'Catálogos' })
  expect(within(catalogs).getAllByRole('link').map((link) => link.textContent)).toEqual(['Kinds'])
  expect(within(catalogs).getByRole('link', { name: 'Kinds' })).toHaveAttribute('href', '#/sample.kind')
  // The title is one of the module: the groups are still the module and the core.
  expect(within(sidebar()).getAllByRole('button').map((button) => button.textContent)).toEqual(['Sample module', 'Acceso'])
})

test('a module of which the account sees no catalog shows no title of catalogs', async () => {
  serve({ ...frame(), ...screens })
  open('#/sample.request')

  await screen.findByRole('cell', { name: 'Only' })

  expect(within(sidebar()).queryByText('Catálogos')).not.toBeInTheDocument()
})

test('an account that only sees catalogs of a module gets its group with them alone', async () => {
  serve({
    ...frame(), 'GET /api/meta': ok([kinds]),
    'GET /api/meta/sample.kind': ok({ ...request, ...kinds, catalog: { nameMaxLength: 20, toneField: null } }),
    'GET /api/docs/sample.kind': ok([]),
  })
  open('#/sample.kind')

  await screen.findByText('Todavía no hay ninguno.')

  expect(options().slice(0, 1)).toEqual(['Kinds'])
  expect(within(sidebar()).getByRole('list', { name: 'Catálogos' })).toBeInTheDocument()
  expect(within(sidebar()).queryByRole('link', { name: 'Request' })).not.toBeInTheDocument()
  expect(within(sidebar()).getByRole('link', { name: 'Kinds' })).toHaveAttribute('aria-current', 'page')
})

test('the search finds a catalog under the title of its module', async () => {
  serve({ ...frame(), 'GET /api/meta': ok([kinds, work]), ...screens })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })

  await userEvent.type(screen.getByRole('searchbox', { name: 'Buscar opción' }), 'kin')

  expect(options()).toEqual(['Kinds'])
  expect(within(sidebar()).getAllByRole('button').map((button) => button.textContent)).toEqual(['Sample module'])
})


test('account menu switches language and updates screen without signing out', async () => {
  serve({ ...frame(), ...screens })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })

  await userEvent.click(screen.getByRole('button', { name: /Ana Admin/i }))
  await userEvent.click(screen.getByRole('button', { name: 'English' }))

  expect(await screen.findByRole('link', { name: 'New' })).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: /Ana Admin/i }))
  await userEvent.click(screen.getByRole('button', { name: 'Español' }))
  expect(await screen.findByRole('link', { name: 'Nuevo' })).toBeInTheDocument()
})

test('top bar places logo and module before the sidebar toggle button', async () => {
  serve({ ...frame(), ...screens })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })

  const header = screen.getByRole('banner')
  const children = [...header.children].map((el) => el.className)
  expect(children.indexOf('logo')).toBeLessThan(children.indexOf('icon'))
  expect(children.indexOf('where')).toBeLessThan(children.indexOf('icon'))
  expect(children.indexOf('icon')).toBeLessThan(children.indexOf('search'))
})

test('the menu of the account closes when the cursor leaves it with the tab key, and the cursor goes on its way', async () => {
  serve({ ...frame(), ...screens })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })

  await openAccount()
  // Inside it, the tab key goes from one thing to the next: both languages, the password and leaving.
  for (let step = 0; step < 4; step++) await userEvent.tab()
  expect(screen.getByRole('menuitem', { name: 'Salir' })).toHaveFocus()
  await userEvent.tab()

  expect(screen.queryByRole('menu')).not.toBeInTheDocument()
  expect(document.activeElement).not.toBe(document.body)
  expect(screen.getByRole('button', { name: 'Ana Admin' })).not.toHaveFocus()

  // Backwards too, from its button to the search.
  await openAccount()
  await userEvent.tab({ shift: true })
  expect(screen.queryByRole('menu')).not.toBeInTheDocument()
  expect(screen.getByRole('searchbox')).toHaveFocus()
})

test('the language in sight is marked in the menu of the account, and choosing one leaves the cursor on its button', async () => {
  serve({ ...frame(), ...screens })
  open('#/sample.request')
  await screen.findByRole('cell', { name: 'Only' })
  const languages = () => within(screen.getByRole('group', { name: /Idioma|Language/ })).getAllByRole('button').map((one) => [one.textContent, one.getAttribute('aria-pressed')])

  await openAccount()
  expect(languages()).toEqual([['Español', 'true'], ['English', 'false']])
  await userEvent.click(screen.getByRole('button', { name: 'English' }))

  expect(screen.getByRole('button', { name: 'Ana Admin' })).toHaveFocus()
  await userEvent.keyboard('{Enter}')
  expect(languages()).toEqual([['Español', 'false'], ['English', 'true']])
})

// ---- On a phone the sidebar is a drawer over the screen ----

describe('on a phone', () => {
  const width = (value: number) => {
    Object.defineProperty(window, 'innerWidth', { configurable: true, value })
    fireEvent(window, new Event('resize'))
  }
  beforeEach(() => width(390))
  afterEach(() => width(1024))

  const opener = () => screen.getByRole('button', { name: 'Mostrar el menú' })
  const search = () => within(sidebar()).getByRole('searchbox', { name: 'Buscar opción' })
  const isClosed = () => expect(document.getElementById('sidebar')).toHaveAttribute('inert')

  async function openDrawer(signedIn = account()) {
    serve({ ...frame(signedIn), ...screens, 'GET /api/users': ok([]) })
    open('#/sample.request')
    await screen.findByRole('cell', { name: 'Only' })
    await userEvent.click(opener())
  }

  test('the drawer takes the cursor and leaves the rest out of reach; Escape closes it and gives the cursor back', async () => {
    await openDrawer()

    expect(search()).toHaveFocus()
    // Out of reach of the keyboard and of a screen reader: the Tab key has nowhere else in the page to go.
    expect(document.querySelector('.app-header')).toHaveAttribute('inert')
    expect(document.querySelector('.frame-main')).toHaveAttribute('inert')

    await userEvent.keyboard('{Escape}')
    isClosed()
    expect(document.querySelector('.app-header')).not.toHaveAttribute('inert')
    expect(document.querySelector('.frame-main')).not.toHaveAttribute('inert')
    expect(opener()).toHaveFocus()
  })

  test('what was searched is gone the next time the drawer opens', async () => {
    await openDrawer()
    await userEvent.type(search(), 'usu')
    expect(options()).toEqual(['Usuarios'])

    await userEvent.click(within(sidebar()).getByRole('button', { name: 'Cerrar navegación' }))
    isClosed()
    await userEvent.click(opener())

    expect(search()).toHaveValue('')
    expect(options()).toHaveLength(4)
  })

  test('going back closes the drawer and stays on the screen', async () => {
    await openDrawer()

    window.history.back()

    await waitFor(isClosed)
    expect(window.location.hash).toBe('#/sample.request')
    expect(opener()).toHaveFocus()
  })

  test('an option of the drawer takes its place in the history: going back leads to the screen of before', async () => {
    await openDrawer()

    await userEvent.click(within(sidebar()).getByRole('link', { name: 'Usuarios' }))
    expect(await screen.findByRole('heading', { name: 'Usuarios' })).toBeInTheDocument()
    isClosed()

    window.history.back()
    await waitFor(() => expect(window.location.hash).toBe('#/sample.request'))
  })

  test('a drawer that was closed leaves nothing in the history', async () => {
    await openDrawer()
    const state = () => (window.history.state as { drawer?: boolean } | null)?.drawer === true
    expect(state()).toBe(true)

    await userEvent.keyboard('{Escape}')

    await waitFor(() => expect(state()).toBe(false))
    expect(window.location.hash).toBe('#/sample.request')
  })

  test('loading the page again with the drawer open does not leave a going back that does nothing', async () => {
    window.location.hash = '#/sample.request'
    const back = vi.spyOn(window.history, 'back').mockImplementation(() => {})
    // As the browser leaves it: the entry of the drawer is still there, and the drawer is not.
    window.history.pushState({ drawer: true }, '')
    serve({ ...frame(), ...screens })

    render(<StrictMode><App /></StrictMode>)
    await screen.findByRole('cell', { name: 'Only' })

    isClosed()
    expect(back).toHaveBeenCalledTimes(1)
    back.mockRestore()
  })

  test('the drawer has only what the account may see', async () => {
    await openDrawer(account({ isAdministrator: false, permissions: grants('sample.request.read:own') }))

    expect(options()).toEqual(['Request'])
    expect(within(sidebar()).queryByText('Acceso')).not.toBeInTheDocument()
  })

  test('on a wider window it is a sidebar again, and nothing is left out of reach', async () => {
    await openDrawer()

    width(1024)

    expect(document.querySelector('.app-header')).not.toHaveAttribute('inert')
    expect(document.querySelector('.frame-main')).not.toHaveAttribute('inert')
    expect(options()).toHaveLength(4)
  })
})
