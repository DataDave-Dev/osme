// SPDX-License-Identifier: LGPL-3.0-or-later
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import App from './App'
import { account, frame, markedAndAsked, ok, readTheReview, record, rejected, request, serve, signedOut, systemAccount } from './test-helpers'

const SESSION = 'GET /api/session'
const screens = { 'GET /api/meta/sample.request': ok(request), 'GET /api/docs/sample.request': ok([record('1', 'Only')]) }
const temporary = account({ account: { id: 'me', username: 'rsoto', name: 'Rosa Soto', mustChangePassword: true, isSystem: false } })

const bodyOf = (fetchMock: ReturnType<typeof serve>, method: string, url: string) =>
  JSON.parse(fetchMock.mock.calls.find(([u, init]) => u === url && init?.method === method)![1]!.body as string)

// The initial setup is what the system account sees, signed in, while there is no company (change 0-2-2).
const SETUP = () => ({ [SESSION]: ok(systemAccount()) })
const next = () => userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
const posts = (fetchMock: ReturnType<typeof serve>) => fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')

/** Walks the initial setup up to the step that asks for the username and the password. */
async function toAccessStep() {
  await userEvent.type(await screen.findByLabelText('Nombre de la empresa'), 'Acme')
  await next()
  await userEvent.type(screen.getByLabelText('Nombre'), 'Ana')
  await userEvent.type(screen.getByLabelText('Apellido paterno'), 'Admin')
  await next()
  return screen.getByLabelText('Contraseña')
}

// ---- The first screen comes from what the server says ----

test('the system account, inside without a company, sees the initial setup and nothing else, and no code is asked', async () => {
  serve(SETUP())
  render(<App />)

  expect(await screen.findByRole('heading', { name: '¿Cómo se llama tu empresa?' })).toBeInTheDocument()
  expect(screen.queryByRole('navigation')).not.toBeInTheDocument()
  await toAccessStep()
  expect(screen.queryByLabelText(/Código/)).not.toBeInTheDocument()
})

test('on an installation without company whoever has no session sees the sign-in, with no company to name', async () => {
  serve({ [SESSION]: ok({ state: 'signed_out' }) })
  render(<App />)

  expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeInTheDocument()
  expect(screen.queryByRole('heading', { name: '¿Cómo se llama tu empresa?' })).not.toBeInTheDocument()
  expect(screen.queryByText('Empresa')).not.toBeInTheDocument()
})

test('the system account with the temporary password changes it first, and then comes the initial setup', async () => {
  const waiting = systemAccount({ account: { id: 'sys', username: 'system', name: null, mustChangePassword: true, isSystem: true } })
  serve({ [SESSION]: ok(waiting), 'POST /api/session/password': ok(systemAccount()) })
  render(<App />)

  expect(await screen.findByRole('heading', { name: 'Cambiar contraseña' })).toBeInTheDocument()
  expect(screen.queryByLabelText('Nombre de la empresa')).not.toBeInTheDocument()
  await userEvent.type(screen.getByLabelText('Contraseña actual'), 'abcde-fghij-kmnpq-rstu2')
  await userEvent.type(screen.getByLabelText('Contraseña nueva'), 'Abcdef1!')
  await userEvent.type(screen.getByLabelText('Repetir contraseña nueva'), 'Abcdef1!')
  await userEvent.click(screen.getByRole('button', { name: 'Cambiar contraseña' }))

  expect(await screen.findByRole('heading', { name: '¿Cómo se llama tu empresa?' })).toBeInTheDocument()
})

test('nobody signed in shows the sign-in screen and nothing else', async () => {
  serve({ [SESSION]: ok(signedOut) })
  render(<App />)

  expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeInTheDocument()
  expect(screen.getByLabelText('Usuario')).toBeInTheDocument()
  expect(screen.getByLabelText('Contraseña')).toHaveAttribute('type', 'password')
  expect(screen.getByLabelText('Usuario').closest('.panel')).toContainElement(screen.getByRole('button', { name: 'Entrar' }))
  expect(screen.getByText(/Pide una temporal/)).toBeInTheDocument()
  expect(screen.queryByRole('navigation')).not.toBeInTheDocument()
})

test('with a temporary password the only screen is the one that changes it', async () => {
  serve({ [SESSION]: ok(temporary) })
  render(<App />)

  expect(await screen.findByText('Tu contraseña es temporal. Cámbiala para continuar.')).toBeInTheDocument()
  // Like the entrance, it goes in a card.
  expect(screen.getByRole('heading', { name: 'Cambiar contraseña' }).closest('.door-panel')).toHaveClass('panel')
  expect(screen.getByLabelText('Contraseña actual')).toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Salir' })).toBeInTheDocument()
  expect(screen.queryByRole('navigation')).not.toBeInTheDocument()
})

test('a signed-in account lands in the application', async () => {
  serve({ ...frame(), ...screens })
  render(<App />)

  expect(await screen.findByRole('cell', { name: 'Only' })).toBeInTheDocument()
})

test('when the server does not answer at the start the application says so and retries', async () => {
  let alive = false
  serve({
    [SESSION]: () => {
      if (!alive) throw new TypeError('Failed to fetch')
      return ok(signedOut)
    },
  })
  render(<App />)

  expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo hablar con el servidor')
  expect(screen.getByRole('alert')).toHaveClass('screen-message', 'danger')
  alive = true
  await userEvent.click(screen.getByRole('button', { name: 'Reintentar' }))

  expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeInTheDocument()
})

test('an answer of no session on any screen leads to the sign-in screen', async () => {
  let signedIn = true
  serve({
    ...frame(),
    [SESSION]: () => ok(signedIn ? account() : signedOut),
    'GET /api/meta/sample.request': ok(request),
    'GET /api/docs/sample.request': () => {
      signedIn = false
      return rejected('unauthenticated')
    },
  })
  window.location.hash = '#/sample.request'
  render(<App />)

  expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeInTheDocument()
})

// ---- The half that carries the brand ----

test('the sign-in screen says which company is entered, with the logo of the module, a welcome and the licence', async () => {
  serve({ [SESSION]: ok(signedOut) })
  render(<App />)

  const brand = await screen.findByRole('banner')
  expect(within(brand).getByRole('img', { name: 'OSME IT Desk' })).toHaveAttribute('src', '/api/packages/itdesk/logo-dark')
  expect(within(brand).getByText('Empresa')).toBeInTheDocument()
  expect(within(brand).getByText('Acme')).toBeInTheDocument()
  expect(within(brand).getByText('Mesa de ayuda de TI interno. Entra con tu usuario para ver y registrar tickets.')).toBeInTheDocument()
  expect(within(brand).getByText('OSME · LGPL-3.0-or-later')).toBeInTheDocument()
  expect(within(screen.getByRole('main')).getByText('TI interno')).toBeInTheDocument()
  expect(screen.getByText('Conexión cifrada')).toBeInTheDocument()
})

test('when the module brings no logo the screens before a session show the one of OSME', async () => {
  serve({ [SESSION]: ok(signedOut) })
  render(<App />)

  fireEvent.error(await screen.findByRole('img', { name: 'OSME IT Desk' }))

  expect(screen.getByRole('img', { name: 'OSME' })).not.toHaveAttribute('src', expect.stringContaining('/api/'))
  expect(screen.queryByRole('img', { name: 'OSME IT Desk' })).not.toBeInTheDocument()
})

test('the initial setup and the temporary password carry the same half, without the welcome of the sign-in', async () => {
  serve(SETUP())
  const first = render(<App />)

  const setup = await screen.findByRole('banner')
  expect(within(setup).getByRole('img', { name: 'OSME IT Desk' })).toBeInTheDocument()
  expect(within(setup).getByText('OSME · LGPL-3.0-or-later')).toBeInTheDocument()
  expect(within(setup).getByText('Pon en marcha tu instalación')).toBeInTheDocument()
  expect(within(setup).getByText('Se hace una sola vez en esta instalación.')).toBeInTheDocument()
  expect(screen.queryByText(/Mesa de ayuda/)).not.toBeInTheDocument()
  first.unmount()

  serve({ [SESSION]: ok(temporary) })
  render(<App />)

  const change = await screen.findByRole('banner')
  expect(within(change).getByRole('img', { name: 'OSME IT Desk' })).toBeInTheDocument()
  expect(within(change).getByText('Acme')).toBeInTheDocument()
  expect(within(change).getByText('OSME · LGPL-3.0-or-later')).toBeInTheDocument()
  expect(screen.queryByText(/Mesa de ayuda/)).not.toBeInTheDocument()
})

test('the three screens before a session share one brand half, with the hexagon of the logo behind it', async () => {
  for (const state of [systemAccount(), signedOut, temporary]) {
    serve({ [SESSION]: ok(state) })
    const shown = render(<App />)

    const brand = await screen.findByRole('banner')
    expect(brand).toHaveClass('door-brand')
    expect(brand.querySelector('svg.door-motif')).toHaveAttribute('aria-hidden', 'true')
    shown.unmount()
  }
})

// ---- Signing in ----

test('the password of the sign-in can be shown and hidden again, and only there', async () => {
  serve({ [SESSION]: ok(signedOut) })
  const first = render(<App />)
  const password = await screen.findByLabelText('Contraseña')
  const show = screen.getByRole('button', { name: 'Mostrar contraseña' })
  await userEvent.type(password, 'Abcdef1!')

  expect(show).toHaveAttribute('aria-pressed', 'false')
  await userEvent.click(show)
  expect(password).toHaveAttribute('type', 'text')
  expect(password).toHaveValue('Abcdef1!')
  expect(show).toHaveAttribute('aria-pressed', 'true')

  await userEvent.click(show)
  expect(password).toHaveAttribute('type', 'password')
  first.unmount()

  serve(SETUP())
  render(<App />)
  await toAccessStep()
  expect(screen.queryByRole('button', { name: 'Mostrar contraseña' })).not.toBeInTheDocument()
})


test('the right username and password get into the application, from the keyboard', async () => {
  const fetchMock = serve({ ...frame(), [SESSION]: ok(signedOut), 'POST /api/session': ok(account()), ...screens })
  render(<App />)

  await userEvent.type(await screen.findByLabelText('Usuario'), 'admin')
  await userEvent.type(screen.getByLabelText('Contraseña'), 'Abcdef1!{Enter}')

  expect(await screen.findByRole('cell', { name: 'Only' })).toBeInTheDocument()
  expect(bodyOf(fetchMock, 'POST', '/api/session')).toEqual({ username: 'admin', password: 'Abcdef1!' })
  // Inside, the screen names the account and offers what its roles grant.
  expect(screen.getByRole('banner')).toHaveTextContent('Ana Admin')
  const sections = within(screen.getByRole('navigation', { name: 'Secciones' }))
  expect(sections.getAllByRole('link').map((link) => link.textContent)).toEqual(['Request', 'Usuarios', 'Roles', 'Ajustes de acceso'])
})

test('a refused sign-in says so without saying which was wrong, and can be tried again', async () => {
  serve({ [SESSION]: ok(signedOut), 'POST /api/session': rejected('invalid_credentials') })
  render(<App />)

  await userEvent.type(await screen.findByLabelText('Usuario'), 'admin')
  await userEvent.type(screen.getByLabelText('Contraseña'), 'nope')
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('El usuario o la contraseña no son correctos.')
  expect(screen.getByLabelText('Usuario')).toHaveValue('admin')
  expect(screen.getByRole('button', { name: 'Entrar' })).not.toHaveAttribute('aria-disabled')
})

test('too many sign-ins are told apart from a wrong one, and say how long to wait', async () => {
  serve({ [SESSION]: ok(signedOut), 'POST /api/session': rejected('too_many_attempts') })
  render(<App />)

  await userEvent.type(await screen.findByLabelText('Usuario'), 'admin')
  await userEvent.type(screen.getByLabelText('Contraseña'), 'Abcdef1!')
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('Demasiados intentos. Espera un minuto y vuelve a intentarlo.')
  expect(screen.getByLabelText('Usuario')).toHaveValue('admin')
  expect(screen.getByRole('button', { name: 'Entrar' })).not.toHaveAttribute('aria-disabled')
})

// ---- Remembering the username ----

const REMEMBERED = 'osme.username'
const remember = () => screen.getByRole('checkbox', { name: 'Recordar mi usuario' })

async function enter(username: string, password = 'Abcdef1!') {
  const box = await screen.findByLabelText('Usuario')
  await userEvent.clear(box)
  await userEvent.type(box, username)
  await userEvent.type(screen.getByLabelText('Contraseña'), password)
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))
}

test('the first time nothing is remembered: the box is unticked, the username empty and no field takes the focus', async () => {
  serve({ [SESSION]: ok(signedOut) })
  render(<App />)

  expect(await screen.findByLabelText('Usuario')).toHaveValue('')
  expect(remember()).not.toBeChecked()
  expect(document.body).toHaveFocus()
})

test('entering with the box ticked remembers the username, and only the username, for the next time', async () => {
  serve({ ...frame(), [SESSION]: ok(signedOut), 'POST /api/session': ok(account()), ...screens })
  const first = render(<App />)
  await screen.findByLabelText('Usuario')
  await userEvent.click(remember())
  await enter('admin')
  expect(await screen.findByRole('cell', { name: 'Only' })).toBeInTheDocument()

  expect(window.localStorage.getItem(REMEMBERED)).toBe('admin')
  expect(JSON.stringify([{ ...window.localStorage }, { ...window.sessionStorage }, document.cookie])).not.toContain('Abcdef1!')
  first.unmount()

  serve({ [SESSION]: ok(signedOut) })
  render(<App />)

  expect(await screen.findByLabelText('Usuario')).toHaveValue('admin')
  expect(remember()).toBeChecked()
  expect(screen.getByLabelText('Contraseña')).toHaveValue('')
  await waitFor(() => expect(screen.getByLabelText('Contraseña')).toHaveFocus())
})

test('a refused sign-in remembers nothing, and does not forget what was remembered', async () => {
  serve({ [SESSION]: ok(signedOut), 'POST /api/session': rejected('invalid_credentials') })
  const first = render(<App />)
  await screen.findByLabelText('Usuario')
  await userEvent.click(remember())
  await enter('admn', 'nope')
  await screen.findByRole('alert')

  expect(window.localStorage.getItem(REMEMBERED)).toBeNull()
  first.unmount()

  // With one already remembered the box comes ticked: the one typed is not kept, the one there stays.
  window.localStorage.setItem(REMEMBERED, 'admin')
  const second = render(<App />)
  await screen.findByLabelText('Usuario')
  expect(remember()).toBeChecked()
  await enter('admn', 'nope')
  await screen.findByRole('alert')

  expect(window.localStorage.getItem(REMEMBERED)).toBe('admin')
  second.unmount()

  // Nor does a refused one with the box unticked forget it.
  render(<App />)
  await screen.findByLabelText('Usuario')
  await userEvent.click(remember())
  expect(remember()).not.toBeChecked()
  await enter('admn', 'nope')
  await screen.findByRole('alert')

  expect(window.localStorage.getItem(REMEMBERED)).toBe('admin')
})

test('entering with the box unticked forgets the username that was remembered', async () => {
  window.localStorage.setItem(REMEMBERED, 'admin')
  serve({ ...frame(), [SESSION]: ok(signedOut), 'POST /api/session': ok(account()), ...screens })
  render(<App />)
  expect(await screen.findByLabelText('Usuario')).toHaveValue('admin')

  await userEvent.click(remember())
  expect(window.localStorage.getItem(REMEMBERED)).toBe('admin')
  await userEvent.type(screen.getByLabelText('Contraseña'), 'Abcdef1!')
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))
  expect(await screen.findByRole('cell', { name: 'Only' })).toBeInTheDocument()

  expect(window.localStorage.getItem(REMEMBERED)).toBeNull()
})

test('what is remembered is the username the server knows, not what was typed', async () => {
  serve({ ...frame(), [SESSION]: ok(signedOut), 'POST /api/session': ok(account()), ...screens })
  render(<App />)
  await screen.findByLabelText('Usuario')
  await userEvent.click(remember())
  await enter(' ADMIN ')
  expect(await screen.findByRole('cell', { name: 'Only' })).toBeInTheDocument()

  expect(window.localStorage.getItem(REMEMBERED)).toBe('admin')
})

test.each(['   ', 'ab', 'a b', 'Admin', '<img src=x>', 'a'.repeat(51)])(
  'something kept that is not a username (%j) counts as nothing remembered',
  async (kept) => {
    window.localStorage.setItem(REMEMBERED, kept)
    serve({ [SESSION]: ok(signedOut) })
    render(<App />)

    expect(await screen.findByLabelText('Usuario')).toHaveValue('')
    expect(remember()).not.toBeChecked()
    expect(document.body).toHaveFocus()
  },
)

test.each(['a.b-c_9', 'abc', 'a'.repeat(50)])('a username of any allowed shape (%j) is remembered', async (kept) => {
  window.localStorage.setItem(REMEMBERED, kept)
  serve({ [SESSION]: ok(signedOut) })
  render(<App />)

  expect(await screen.findByLabelText('Usuario')).toHaveValue(kept)
  expect(remember()).toBeChecked()
})

test('holding Enter down sends the sign-in once: a refusal each time would lock the account', async () => {
  serve({ [SESSION]: ok(signedOut) })
  render(<App />)
  const username = await screen.findByLabelText('Usuario')
  const held = { key: 'Enter', repeat: true }

  // What a key held down does is stopped before the browser takes it for one more press.
  expect(fireEvent.keyDown(screen.getByRole('button', { name: 'Entrar' }), held)).toBe(false)
  expect(fireEvent.keyDown(username, held)).toBe(false)
  expect(fireEvent.keyDown(username, { key: 'Enter' })).toBe(true)
  expect(fireEvent.keyDown(username, { key: 'a', repeat: true })).toBe(true)
})

test('while the sign-in travels the box cannot be changed', async () => {
  serve({ [SESSION]: ok(signedOut), 'POST /api/session': () => new Promise(() => {}) })
  render(<App />)
  await screen.findByLabelText('Usuario')
  expect(remember()).not.toHaveAttribute('aria-disabled')
  await enter('admin')

  // Said and not disabled for the browser, which would take the cursor from it.
  expect(remember()).toHaveAttribute('aria-disabled', 'true')
  await userEvent.click(remember())
  expect(remember()).not.toBeChecked()
})

test('without storage in the browser the entrance works and remembers nothing', async () => {
  const blocked = () => {
    throw new DOMException('denied', 'SecurityError')
  }
  vi.spyOn(Storage.prototype, 'getItem').mockImplementation(blocked)
  vi.spyOn(Storage.prototype, 'setItem').mockImplementation(blocked)
  vi.spyOn(Storage.prototype, 'removeItem').mockImplementation(blocked)
  serve({ ...frame(), [SESSION]: ok(signedOut), 'POST /api/session': ok(account()), ...screens })
  render(<App />)

  expect(await screen.findByLabelText('Usuario')).toHaveValue('')
  expect(remember()).not.toBeChecked()
  await userEvent.click(remember())
  await enter('admin')
  expect(await screen.findByRole('cell', { name: 'Only' })).toBeInTheDocument()
})

// ---- Initial setup ----

/** Fills the three steps that ask for something and stops at the review. */
async function fillSetup(password = 'Abcdef1!', repeat = password) {
  await userEvent.type(await screen.findByLabelText('Nombre de la empresa'), 'Acme')
  await next()
  await userEvent.type(screen.getByLabelText('Nombre'), 'Ana')
  await userEvent.type(screen.getByLabelText('Apellido paterno'), 'Admin')
  await next()
  await userEvent.type(screen.getByLabelText('Usuario'), 'admin')
  await userEvent.type(screen.getByLabelText('Contraseña'), password)
  await userEvent.type(screen.getByLabelText('Repetir contraseña'), repeat)
  await next()
}

const create = () => {
  readTheReview()
  return userEvent.click(screen.getByRole('button', { name: 'Crear empresa y entrar' }))
}
const stepNames = () => within(screen.getByRole('list', { name: 'Pasos' })).getAllByRole('listitem')

test('the setup is asked in four steps, one at a time, and says which one is being filled', async () => {
  const fetchMock = serve(SETUP())
  render(<App />)

  expect(await screen.findByRole('heading', { name: '¿Cómo se llama tu empresa?' })).toBeInTheDocument()
  expect(screen.getByText('Es el nombre que verán todos al entrar.')).toBeInTheDocument()
  expect(screen.getByText('Paso 1 de 4')).toBeInTheDocument()
  expect(stepNames().map((step) => step.textContent)).toEqual(['1Empresa', '2Tu cuenta', '3Acceso', '4Revisar'])
  expect(stepNames()[0]).toHaveAttribute('aria-current', 'step')
  expect(screen.queryByLabelText('Nombre')).not.toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Anterior' })).not.toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Crear empresa y entrar' })).not.toBeInTheDocument()

  await userEvent.type(screen.getByLabelText('Nombre de la empresa'), 'Acme{Enter}')

  expect(screen.getByRole('heading', { name: '¿Quién administra?' })).toBeInTheDocument()
  expect(screen.getByText('Tus datos: serás la primera persona con acceso.')).toBeInTheDocument()
  expect(screen.getByText('Paso 2 de 4')).toBeInTheDocument()
  expect(screen.queryByLabelText('Nombre de la empresa')).not.toBeInTheDocument()
  expect(screen.getByLabelText('Apellido materno (opcional)')).toBeInTheDocument()
  expect(stepNames()[0]).toHaveClass('done')
  expect(stepNames()[0].textContent).toBe('HechoEmpresaAcme')
  expect(stepNames()[1]).toHaveAttribute('aria-current', 'step')

  await userEvent.type(screen.getByLabelText('Nombre'), 'Ana')
  await userEvent.type(screen.getByLabelText('Apellido paterno'), 'Admin')
  await next()

  expect(screen.getByRole('heading', { name: 'Elige cómo vas a entrar' })).toBeInTheDocument()
  expect(screen.getByText('Tu usuario y tu contraseña de administrador.')).toBeInTheDocument()
  expect(screen.getByText('Paso 3 de 4')).toBeInTheDocument()
  expect(stepNames()[1].textContent).toBe('HechoTu cuentaAna Admin')
  expect(posts(fetchMock)).toHaveLength(0)
})

test('going back keeps what was typed in every step', async () => {
  serve(SETUP())
  render(<App />)
  await fillSetup()

  await userEvent.click(screen.getByRole('button', { name: 'Anterior' }))
  expect(screen.getByLabelText('Usuario')).toHaveValue('admin')
  expect(screen.getByLabelText('Contraseña')).toHaveValue('Abcdef1!')
  expect(screen.getByLabelText('Repetir contraseña')).toHaveValue('Abcdef1!')

  await userEvent.click(screen.getByRole('button', { name: 'Anterior' }))
  expect(screen.getByLabelText('Nombre')).toHaveValue('Ana')
  expect(screen.getByLabelText('Apellido paterno')).toHaveValue('Admin')

  await userEvent.click(screen.getByRole('button', { name: 'Anterior' }))
  expect(screen.getByLabelText('Nombre de la empresa')).toHaveValue('Acme')
  expect(stepNames()[0]).not.toHaveClass('done')
})

test('changing of step, forward or back, leaves the cursor in the first field of the step that arrives', async () => {
  serve(SETUP())
  render(<App />)

  await userEvent.type(await screen.findByLabelText('Nombre de la empresa'), 'Acme')
  await next()
  await waitFor(() => expect(screen.getByLabelText('Nombre')).toHaveFocus())

  await userEvent.type(screen.getByLabelText('Nombre'), 'Ana')
  await userEvent.type(screen.getByLabelText('Apellido paterno'), 'Admin')
  await next()
  await waitFor(() => expect(screen.getByLabelText('Usuario')).toHaveFocus())

  // The review asks for nothing: coming back from it is arriving at a step like any other.
  await userEvent.type(screen.getByLabelText('Usuario'), 'admin')
  await userEvent.type(screen.getByLabelText('Contraseña'), 'Abcdef1!')
  await userEvent.type(screen.getByLabelText('Repetir contraseña'), 'Abcdef1!')
  await next()
  await waitFor(() => expect(screen.getByRole('heading', { name: 'Revisa antes de crear' })).toHaveFocus())
  await userEvent.click(screen.getByRole('button', { name: 'Anterior' }))
  await waitFor(() => expect(screen.getByLabelText('Usuario')).toHaveFocus())

  await userEvent.click(screen.getByRole('button', { name: 'Anterior' }))
  await waitFor(() => expect(screen.getByLabelText('Nombre')).toHaveFocus())

  await userEvent.click(screen.getByRole('button', { name: 'Anterior' }))
  await waitFor(() => expect(screen.getByLabelText('Nombre de la empresa')).toHaveFocus())
})

test('a step is not left with something required empty: it says which, takes the cursor there and sends nothing', async () => {
  const fetchMock = serve(SETUP())
  render(<App />)

  const company = await screen.findByLabelText('Nombre de la empresa')
  expect(company).toBeRequired()
  await userEvent.type(company, '  ')
  await next()
  expect(screen.getByText('Paso 1 de 4')).toBeInTheDocument()
  expect(company).toBeInvalid()
  expect(company).toHaveAccessibleDescription('Este dato es obligatorio.')
  expect(company).toHaveFocus()
  expect(screen.getByRole('alert')).toHaveTextContent('Hay datos por corregir.')

  await userEvent.type(company, 'Acme')
  expect(company).not.toBeInvalid()
  await next()
  expect(screen.getByText('Paso 2 de 4')).toBeInTheDocument()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()

  // Both missing are marked at once, the cursor goes to the first, and the optional one asks nothing.
  await next()
  expect(screen.getByText('Paso 2 de 4')).toBeInTheDocument()
  expect(screen.getByLabelText('Nombre')).toHaveFocus()
  expect(screen.getByLabelText('Apellido paterno')).toHaveAccessibleDescription('Este dato es obligatorio.')
  expect(markedAndAsked()[0]).toEqual(markedAndAsked()[1])
  expect(screen.getByLabelText('Apellido materno (opcional)')).not.toBeInvalid()
  expect(screen.getByLabelText('Apellido materno (opcional)')).not.toBeRequired()
  // With only the first surname missing, the step stays, marks it alone and the cursor goes to it.
  await userEvent.type(screen.getByLabelText('Nombre'), 'Ana')
  await next()
  expect(screen.getByText('Paso 2 de 4')).toBeInTheDocument()
  expect(screen.getByLabelText('Nombre')).not.toBeInvalid()
  expect(screen.getByLabelText('Apellido paterno')).toHaveAccessibleDescription('Este dato es obligatorio.')
  expect(screen.getByLabelText('Apellido paterno')).toHaveFocus()
  expect(posts(fetchMock)).toHaveLength(0)
  await userEvent.type(screen.getByLabelText('Apellido paterno'), 'Admin')
  await next()

  expect(screen.getByText('Paso 3 de 4')).toBeInTheDocument()
  await next()
  expect(screen.getByText('Paso 3 de 4')).toBeInTheDocument()
  for (const label of ['Usuario', 'Contraseña', 'Repetir contraseña']) {
    expect(screen.getByLabelText(label)).toBeInvalid()
  }
  expect(markedAndAsked()[0]).toEqual(markedAndAsked()[1])
  expect(posts(fetchMock)).toHaveLength(0)
})

test('going on judges nothing but what is empty, and going back asks for nothing', async () => {
  serve(SETUP())
  render(<App />)
  await toAccessStep()

  // Also after the step was held back: going back takes the marks and the notice with it.
  await next()
  expect(screen.getByRole('alert')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Anterior' }))
  expect(screen.getByText('Paso 2 de 4')).toBeInTheDocument()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  for (const label of ['Nombre', 'Apellido paterno', 'Apellido materno (opcional)']) {
    expect(screen.getByLabelText(label)).not.toBeInvalid()
  }

  await next()
  for (const label of ['Usuario', 'Contraseña', 'Repetir contraseña']) {
    expect(screen.getByLabelText(label)).not.toBeInvalid()
  }
  await userEvent.type(screen.getByLabelText('Usuario'), 'no válido!')
  await userEvent.type(screen.getByLabelText('Contraseña'), 'x')
  await userEvent.type(screen.getByLabelText('Repetir contraseña'), 'x')
  await next()
  expect(screen.getByText('Paso 4 de 4')).toBeInTheDocument()
})

test('the sign-in is not sent with something empty, and carries no asterisks', async () => {
  const fetchMock = serve({ [SESSION]: ok(signedOut) })
  render(<App />)

  await userEvent.type(await screen.findByLabelText('Usuario'), 'rsoto')
  expect(screen.queryByText('*')).not.toBeInTheDocument()
  // No asterisks, but a screen reader is told both must be filled.
  expect(screen.getByLabelText('Usuario')).toBeRequired()
  expect(screen.getByLabelText('Contraseña')).toBeRequired()
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))

  const password = screen.getByLabelText('Contraseña')
  expect(password).toHaveAccessibleDescription('Este dato es obligatorio.')
  expect(password).toHaveFocus()
  expect(screen.getByRole('alert')).toHaveTextContent('Hay datos por corregir.')
  expect(posts(fetchMock)).toHaveLength(0)

  // With the last mark goes the notice of the form.
  await userEvent.type(password, 'x')
  expect(password).not.toBeInvalid()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
})

test('changing the password asks for its three boxes before sending anything', async () => {
  const fetchMock = serve({ [SESSION]: ok(temporary) })
  render(<App />)

  await userEvent.click(await screen.findByRole('button', { name: 'Cambiar contraseña' }))

  for (const label of ['Contraseña actual', 'Contraseña nueva', 'Repetir contraseña nueva']) {
    expect(screen.getByLabelText(label)).toBeRequired()
    expect(screen.getByLabelText(label)).toBeInvalid()
  }
  expect(screen.getByLabelText('Contraseña actual')).toHaveFocus()
  expect(markedAndAsked()[0]).toEqual(markedAndAsked()[1])
  expect(posts(fetchMock)).toHaveLength(0)

  // The notice stays while something is still empty, and goes with the last mark.
  await userEvent.type(screen.getByLabelText('Contraseña actual'), 'a')
  await userEvent.type(screen.getByLabelText('Contraseña nueva'), 'b')
  expect(screen.getByRole('alert')).toBeInTheDocument()
  await userEvent.type(screen.getByLabelText('Repetir contraseña nueva'), 'b')
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
})

test('the review takes the cursor to its title, and a double click on the step before does not confirm it', async () => {
  const fetchMock = serve({ ...frame(), ...SETUP(), 'POST /api/setup': ok(account()), ...screens })
  render(<App />)
  await toAccessStep()
  await userEvent.type(screen.getByLabelText('Usuario'), 'admin')
  await userEvent.type(screen.getByLabelText('Contraseña'), 'Abcdef1!')
  await userEvent.type(screen.getByLabelText('Repetir contraseña'), 'Abcdef1!')

  await next()
  await waitFor(() => expect(screen.getByRole('heading', { name: 'Revisa antes de crear' })).toHaveFocus())
  await userEvent.click(screen.getByRole('button', { name: 'Anterior' }))

  // The second click of a double click lands on the button that creates: it does nothing yet.
  await userEvent.dblClick(screen.getByRole('button', { name: 'Siguiente' }))
  await userEvent.click(screen.getByRole('button', { name: 'Crear empresa y entrar' }))
  expect(posts(fetchMock)).toHaveLength(0)
  expect(screen.getByText('Paso 4 de 4')).toBeInTheDocument()

  await create()
  expect(await screen.findByRole('cell', { name: 'Only' })).toBeInTheDocument()
  expect(posts(fetchMock)).toHaveLength(1)
})

test('the review shows the company, the person and the username, and never the password', async () => {
  const fetchMock = serve(SETUP())
  render(<App />)
  await fillSetup()

  expect(screen.getByRole('heading', { name: 'Revisa antes de crear' })).toBeInTheDocument()
  expect(screen.getByText('Nada se crea hasta que confirmes.')).toBeInTheDocument()
  expect(screen.getByText('Paso 4 de 4')).toBeInTheDocument()
  const review = screen.getByRole('main')
  const said = (term: string) => within(review).getByText(term).nextElementSibling
  expect(said('Nombre de la empresa')).toHaveTextContent('Acme')
  expect(said('Nombre completo')).toHaveTextContent('Ana Admin')
  expect(said('Usuario')).toHaveTextContent('admin')
  // Nowhere on the screen: neither in the review nor in the list of steps.
  expect(document.body).not.toHaveTextContent('Abcdef1!')
  expect(document.body.innerHTML).not.toContain('Abcdef1!')
  expect(document.querySelector('input[type="password"]')).toBeNull()
  expect(within(review).queryByText('Contraseña')).not.toBeInTheDocument()
  // A step already filled says so to who cannot see the tick.
  expect(stepNames()[2].textContent).toBe('HechoAccesoadmin')
  expect(stepNames()[3]).not.toHaveTextContent('Hecho')
  expect(screen.queryByRole('button', { name: 'Siguiente' })).not.toBeInTheDocument()
  expect(posts(fetchMock)).toHaveLength(0)
})

test('the setup shows the rules of the password and of the username before anything is typed', async () => {
  serve(SETUP())
  render(<App />)

  const password = await toAccessStep()
  expect(password).toHaveAccessibleDescription(/De 8 a 128 caracteres.*Una mayúscula.*Una minúscula.*Un número.*Un símbolo/)
  expect(screen.getByLabelText('Usuario')).toHaveAccessibleDescription(/De 3 a 50 caracteres/)
})

test('a complete setup creates the company and leaves the system account inside, named as such', async () => {
  const inside = systemAccount({ company: { name: 'Acme' }, setupRequired: false })
  const fetchMock = serve({ ...frame(inside), ...SETUP(), 'POST /api/setup': ok(inside), ...screens })
  render(<App />)

  await fillSetup()
  await create()

  expect(await screen.findByRole('cell', { name: 'Only' })).toBeInTheDocument()
  expect(bodyOf(fetchMock, 'POST', '/api/setup')).toEqual({
    company_name: 'Acme', given_name: 'Ana', first_surname: 'Admin', second_surname: '', username: 'admin', password: 'Abcdef1!',
  })
  // Where the name of a person would go, the text of the system account.
  expect(screen.getByRole('button', { name: 'Cuenta de sistema' })).toBeInTheDocument()
})

test('passwords that do not match stop the setup before it is sent and take back to their step', async () => {
  const fetchMock = serve(SETUP())
  render(<App />)

  await fillSetup('Abcdef1!', 'Abcdef1?')
  await create()

  const repeat = await screen.findByLabelText('Repetir contraseña')
  expect(screen.getByText('Paso 3 de 4')).toBeInTheDocument()
  expect(repeat).toBeInvalid()
  expect(repeat).toHaveAccessibleDescription('No coincide con la contraseña.')
  await waitFor(() => expect(repeat).toHaveFocus())
  expect(posts(fetchMock)).toHaveLength(0)
})

test('a rejected setup goes back to the step of the first rejected field, marks each broken rule and keeps what was typed', async () => {
  serve({
    ...SETUP(),
    'POST /api/setup': rejected('validation', [
      { field: 'username', code: 'invalid_format' },
      { field: 'password', code: 'missing_uppercase' },
      { field: 'password', code: 'missing_symbol' },
    ]),
  })
  render(<App />)

  await fillSetup('abcdefg1')
  await create()

  expect(await screen.findByRole('alert')).toHaveTextContent('Hay datos por corregir.')
  const username = await screen.findByLabelText('Usuario')
  expect(screen.getByText('Paso 3 de 4')).toBeInTheDocument()
  expect(username).toBeInvalid()
  expect(username).toHaveAccessibleDescription(/Tiene caracteres que no se permiten\./)
  await waitFor(() => expect(username).toHaveFocus())
  const password = screen.getByLabelText('Contraseña')
  expect(password).toBeInvalid()
  expect(password).toHaveValue('abcdefg1')
  const broken = within(document.getElementById('f-password-rules')!).getAllByRole('listitem').filter((rule) => rule.className === 'broken')
  expect(broken.map((rule) => rule.textContent)).toEqual(['Falta: Una mayúscula', 'Falta: Un símbolo'])
})

test('the cursor goes to the rejected field of the step, not to its first one', async () => {
  serve({ ...SETUP(), 'POST /api/setup': rejected('validation', [{ field: 'password', code: 'missing_symbol' }]) })
  render(<App />)

  await fillSetup('Abcdefg1')
  await create()

  const password = await screen.findByLabelText('Contraseña')
  expect(screen.getByText('Paso 3 de 4')).toBeInTheDocument()
  await waitFor(() => expect(password).toHaveFocus())
  expect(screen.getByLabelText('Usuario')).toBeValid()
})

test('while the setup travels there is no going back to a step', async () => {
  serve({ ...SETUP(), 'POST /api/setup': () => new Promise(() => {}) })
  render(<App />)

  await fillSetup()
  expect(screen.getByRole('button', { name: 'Anterior' })).toBeEnabled()
  await create()

  expect(await screen.findByRole('button', { name: 'Creando…' })).toHaveAttribute('aria-disabled', 'true')
  expect(screen.getByRole('button', { name: 'Anterior' })).toBeDisabled()
})

test('a rejection of a field no step asked for leaves the setup on its review', async () => {
  serve({ ...SETUP(), 'POST /api/setup': rejected('validation', [{ field: 'constructor', code: 'required' }]) })
  render(<App />)

  await fillSetup()
  await create()

  expect(await screen.findByRole('alert')).toBeInTheDocument()
  expect(screen.getByText('Paso 4 de 4')).toBeInTheDocument()
})

test('a rejection of the company name goes back to the first step', async () => {
  serve({
    ...SETUP(),
    'POST /api/setup': rejected('validation', [
      { field: 'password', code: 'missing_symbol' },
      { field: 'company_name', code: 'too_long', maxLength: 200 },
    ]),
  })
  render(<App />)

  await fillSetup('Abcdefg1')
  await create()

  const company = await screen.findByLabelText('Nombre de la empresa')
  expect(screen.getByText('Paso 1 de 4')).toBeInTheDocument()
  expect(company).toBeInvalid()
  await waitFor(() => expect(company).toHaveFocus())
  expect(screen.getByRole('alert')).toHaveTextContent('Hay datos por corregir.')
})

test('the reserved username is said under the field, back on its step', async () => {
  serve({ ...SETUP(), 'POST /api/setup': rejected('validation', [{ field: 'username', code: 'reserved' }]) })
  render(<App />)
  await fillSetup()

  await create()

  expect(await screen.findByLabelText('Usuario')).toHaveAccessibleDescription(/Está reservado; elige otro\./)
  expect(screen.getByText('Paso 3 de 4')).toBeInTheDocument()
})

test('the rules are marked as kept while the password is typed, before anything is sent', async () => {
  const fetchMock = serve(SETUP())
  render(<App />)
  const password = await toAccessStep()
  const kept = () =>
    within(document.getElementById('f-password-rules')!).getAllByRole('listitem').filter((rule) => rule.className === 'kept').map((rule) => rule.textContent)

  expect(kept()).toEqual([])
  await userEvent.type(password, 'ab')
  expect(kept()).toEqual(['Cumple: Una minúscula'])
  expect(password).not.toBeInvalid()

  await userEvent.type(password, 'C1')
  expect(kept()).toEqual(['Cumple: Una mayúscula', 'Cumple: Una minúscula', 'Cumple: Un número'])

  await userEvent.type(password, 'defg!')
  expect(kept()).toEqual(['Cumple: De 8 a 128 caracteres', 'Cumple: Una mayúscula', 'Cumple: Una minúscula', 'Cumple: Un número', 'Cumple: Un símbolo'])

  await userEvent.clear(password)
  expect(kept()).toEqual([])
  expect(document.querySelector('.rules .broken')).toBeNull()
  expect(posts(fetchMock)).toHaveLength(0)
})

test('a rule the server rejected stays red until what is typed keeps it', async () => {
  serve({
    ...SETUP(),
    'POST /api/setup': rejected('validation', [{ field: 'password', code: 'missing_uppercase' }, { field: 'password', code: 'missing_symbol' }]),
  })
  render(<App />)
  await fillSetup('abcdefg1')
  await create()
  await screen.findByRole('alert')
  await screen.findByLabelText('Contraseña')
  const rule = (text: string) => screen.getByText(text).closest('li')!

  expect(rule('Una mayúscula')).toHaveClass('broken')
  expect(rule('Un símbolo')).toHaveClass('broken')
  expect(rule('Un número')).toHaveClass('kept')

  await userEvent.type(screen.getByLabelText('Contraseña'), 'Z')

  expect(rule('Una mayúscula')).toHaveClass('kept')
  expect(rule('Un símbolo')).toHaveClass('broken')
  expect(screen.getByLabelText('Contraseña')).toBeInvalid()

  // Once every rejected rule is kept, the box itself stops being marked.
  await userEvent.type(screen.getByLabelText('Contraseña'), '!')
  expect(rule('Un símbolo')).toHaveClass('kept')
  expect(screen.getByLabelText('Contraseña')).not.toBeInvalid()
})

test('repeating the password says whether it matches as soon as something is typed', async () => {
  serve(SETUP())
  render(<App />)
  await toAccessStep()
  const repeat = screen.getByLabelText('Repetir contraseña')
  await userEvent.type(screen.getByLabelText('Contraseña'), 'Abcdef1!')

  expect(repeat).not.toBeInvalid()
  expect(screen.queryByText('Coincide con la contraseña.')).not.toBeInTheDocument()

  await userEvent.type(repeat, 'Abc')
  expect(repeat).toBeInvalid()
  expect(repeat).toHaveAccessibleDescription('No coincide con la contraseña.')

  await userEvent.type(repeat, 'def1!')
  expect(repeat).not.toBeInvalid()
  expect(screen.getByText('Coincide con la contraseña.')).toBeInTheDocument()

  await userEvent.type(screen.getByLabelText('Contraseña'), 'x')
  expect(repeat).toBeInvalid()
})

// ---- Changing the password ----

test('changing a temporary password opens the application', async () => {
  const fetchMock = serve({ ...frame(), [SESSION]: ok(temporary), 'POST /api/session/password': ok(account()), ...screens })
  render(<App />)

  await userEvent.type(await screen.findByLabelText('Contraseña actual'), 'Tempor4l!')
  await userEvent.type(screen.getByLabelText('Contraseña nueva'), 'Qwerty2#')
  await userEvent.type(screen.getByLabelText('Repetir contraseña nueva'), 'Qwerty2#')
  await userEvent.click(screen.getByRole('button', { name: 'Cambiar contraseña' }))

  expect(await screen.findByRole('cell', { name: 'Only' })).toBeInTheDocument()
  expect(bodyOf(fetchMock, 'POST', '/api/session/password')).toEqual({ current_password: 'Tempor4l!', password: 'Qwerty2#' })
})

test('a wrong current password and a new one equal to it are said on their fields', async () => {
  let answer = rejected('validation', [{ field: 'current_password', code: 'wrong_password' }])
  serve({ [SESSION]: ok(temporary), 'POST /api/session/password': () => answer })
  render(<App />)

  await userEvent.type(await screen.findByLabelText('Contraseña actual'), 'Wrong000!')
  await userEvent.type(screen.getByLabelText('Contraseña nueva'), 'Qwerty2#')
  await userEvent.type(screen.getByLabelText('Repetir contraseña nueva'), 'Qwerty2#')
  await userEvent.click(screen.getByRole('button', { name: 'Cambiar contraseña' }))

  const current = screen.getByLabelText('Contraseña actual')
  await screen.findByRole('alert')
  expect(current).toHaveAccessibleDescription('La contraseña actual no es correcta.')
  expect(current).toHaveFocus()

  answer = rejected('validation', [{ field: 'password', code: 'same_as_current' }])
  await userEvent.click(screen.getByRole('button', { name: 'Cambiar contraseña' }))
  expect(await screen.findByText('La contraseña nueva debe ser distinta de la actual.')).toBeInTheDocument()
})

test('with a temporary password one can still leave', async () => {
  serve({ [SESSION]: ok(temporary), 'DELETE /api/session': ok(signedOut) })
  render(<App />)

  await userEvent.click(await screen.findByRole('button', { name: 'Salir' }))

  expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeInTheDocument()
})

test('changing the password with the server too busy says to wait, and keeps what was typed', async () => {
  serve({ ...frame(), ...screens, 'POST /api/session/password': rejected('too_many_attempts') })
  window.location.hash = '#/password'
  render(<App />)

  await userEvent.type(await screen.findByLabelText('Contraseña actual'), 'Abcdef1!')
  await userEvent.type(screen.getByLabelText('Contraseña nueva'), 'Ghijkl2?')
  await userEvent.type(screen.getByLabelText('Repetir contraseña nueva'), 'Ghijkl2?')
  await userEvent.click(screen.getByRole('button', { name: 'Cambiar contraseña' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('Demasiados intentos. Espera un minuto y vuelve a intentarlo.')
  expect(screen.getByLabelText('Contraseña actual')).toHaveValue('Abcdef1!')
  expect(screen.getByRole('button', { name: 'Cambiar contraseña' })).not.toHaveAttribute('aria-disabled')
})

test('a signed-in account changes its own password from inside the application and can cancel', async () => {
  const fetchMock = serve({ ...frame(), ...screens, 'POST /api/session/password': ok(account()) })
  window.location.hash = '#/password'
  render(<App />)

  expect(await screen.findByRole('heading', { name: 'Cambiar contraseña' })).toBeInTheDocument()
  expect(screen.getByRole('navigation', { name: 'Secciones' })).toBeInTheDocument()
  expect(screen.getByRole('link', { name: 'Cancelar' })).toHaveAttribute('href', '#/sample.request')
  // Inside the application a form goes in a card with its buttons in a strip at the foot (decision 0032, proposal 12).
  expect(screen.getByRole('button', { name: 'Cambiar contraseña' }).closest('form')).toHaveClass('form', 'boxed')

  await userEvent.type(screen.getByLabelText('Contraseña actual'), 'Abcdef1!')
  await userEvent.type(screen.getByLabelText('Contraseña nueva'), 'Ghijkl2?')
  await userEvent.type(screen.getByLabelText('Repetir contraseña nueva'), 'Ghijkl2?')
  await userEvent.click(screen.getByRole('button', { name: 'Cambiar contraseña' }))

  // Changed, the account stays inside and lands on its first screen.
  expect(await screen.findByRole('cell', { name: 'Only' })).toBeInTheDocument()
  expect(window.location.hash).toBe('#/sample.request')
  expect(bodyOf(fetchMock, 'POST', '/api/session/password')).toEqual({ current_password: 'Abcdef1!', password: 'Ghijkl2?' })
})

// ---- The language, before being inside ----

const languages = () =>
  within(screen.getByRole('group', { name: /^(Idioma|Language)$/ })).getAllByRole('button').map((one) => [one.textContent, one.getAttribute('aria-pressed')])
const inEnglish = () => userEvent.click(screen.getByRole('button', { name: 'English' }))

test('the sign-in screen goes to English whole, with the company as it was named and what was typed', async () => {
  serve({ [SESSION]: ok(signedOut) })
  render(<App />)
  await userEvent.type(await screen.findByLabelText('Usuario'), 'ana')
  expect(languages()).toEqual([['Español', 'true'], ['English', 'false']])

  await inEnglish()

  expect(screen.getByRole('heading', { name: 'Sign in' })).toBeInTheDocument()
  expect(languages()).toEqual([['Español', 'false'], ['English', 'true']])
  expect(screen.getByLabelText('Username')).toHaveValue('ana')
  expect(screen.getByLabelText('Password')).toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Sign in' })).toBeInTheDocument()
  expect(within(screen.getByRole('main')).getByText('IT Desk')).toBeInTheDocument()
  const brand = screen.getByRole('banner')
  expect(within(brand).getByText('Internal IT help desk. Sign in with your username to view and file tickets.')).toBeInTheDocument()
  expect(within(brand).getByText('Acme')).toBeInTheDocument()

  await userEvent.click(screen.getByRole('button', { name: 'Español' }))
  expect(screen.getByRole('heading', { name: 'Entrar' })).toBeInTheDocument()
})

test('the initial setup offers the language and names no company; changing it in a step keeps what was typed', async () => {
  serve(SETUP())
  render(<App />)
  await userEvent.type(await screen.findByLabelText('Nombre de la empresa'), 'Café Ñandú')
  expect(languages()).toEqual([['Español', 'true'], ['English', 'false']])
  // The step of the list is called the same as the title over the name of a company, which is not there.
  expect(document.querySelector('.door-company')).not.toBeInTheDocument()

  await inEnglish()

  expect(screen.getByRole('heading', { name: 'What is your company called?' })).toBeInTheDocument()
  expect(screen.getByRole('textbox')).toHaveValue('Café Ñandú')
  await userEvent.click(screen.getByRole('button', { name: 'Next' }))
  await userEvent.type(screen.getByLabelText('First name'), 'Ana')
  await userEvent.click(screen.getByRole('button', { name: 'Español' }))
  expect(screen.getByRole('heading', { name: '¿Quién administra?' })).toBeInTheDocument()
  expect(screen.getByLabelText('Nombre')).toHaveValue('Ana')
})

test('whoever must change the password is offered the language, and changing it keeps what was typed', async () => {
  serve({ [SESSION]: ok(temporary) })
  render(<App />)
  await userEvent.type(await screen.findByLabelText('Contraseña nueva'), 'Ghijkl2?')
  expect(languages()).toEqual([['Español', 'true'], ['English', 'false']])

  await inEnglish()

  expect(screen.getByRole('heading', { name: 'Change password' })).toBeInTheDocument()
  expect(screen.getByLabelText('New password')).toHaveValue('Ghijkl2?')
})

test('the initial setup says the step in sight and those already done, for whoever does not see the list', async () => {
  serve(SETUP())
  render(<App />)
  await screen.findByRole('heading', { name: '¿Cómo se llama tu empresa?' })
  expect(screen.getByText('Paso actual: Empresa. Ningún paso completado.')).toBeInTheDocument()

  await toAccessStep()

  expect(screen.getByText('Paso actual: Acceso. Pasos completados: Empresa, Tu cuenta.')).toBeInTheDocument()
})
