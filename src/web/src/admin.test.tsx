// SPDX-License-Identifier: LGPL-3.0-or-later
import { act, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import App from './App'
import type { PermissionCatalog, Role, UserAccount } from './api'
import { frame, markedAndAsked, ok, readTheReview, rejected, serve } from './test-helpers'

const user = (over: Partial<UserAccount> = {}): UserAccount => ({
  id: 'u1', username: 'rsoto', name: 'Rosa Soto', isActive: true, mustChangePassword: false, isLocked: false, isSystem: false,
  roles: [{ id: 'r-tech', name: 'Technician' }],
  ...over,
})

const me = user({ id: 'me', username: 'admin', name: 'Ana Admin', roles: [{ id: 'r-admin', name: 'core.administrator' }] })
const system = user({ id: 'sys', username: 'system', name: null, isSystem: true, roles: [{ id: 'r-admin', name: 'core.administrator' }] })
const assignable = [
  { id: 'r-admin', name: 'core.administrator' },
  { id: 'r-tech', name: 'Technician' },
  { id: 'r-req', name: 'Requester' },
]

const catalog: PermissionCatalog = {
  core: ['core.users', 'core.roles', 'core.access_settings', 'core.change_log', 'core.change_log_export'],
  packages: [
    {
      name: 'sample', label: 'Sample module',
      documents: [{
        key: 'sample.request', label: 'Request', read: 'sample.request.read', create: 'sample.request.create',
        update: 'sample.request.update', history: 'sample.request.history',
      }],
    },
  ],
}

const role = (over: Partial<Role> = {}): Role => ({ id: 'r-own', name: 'Desk', isActive: true, isSystem: false, origin: null, permissions: [], ...over })
const admin = role({ id: 'r-admin', name: 'core.administrator', isSystem: true })
const technician = role({
  id: 'r-tech', name: 'Technician', origin: 'sample',
  permissions: [{ key: 'sample.request.read', scope: 'all' }, { key: 'sample.request.create', scope: 'all' }],
})

function open(hash: string, routes: Record<string, unknown>) {
  const fetchMock = serve({ ...frame(), ...routes })
  window.location.hash = hash
  render(<App />)
  return fetchMock
}

const sent = (fetchMock: ReturnType<typeof serve>, method: string, url: string) =>
  fetchMock.mock.calls.filter(([u, init]) => u === url && init?.method === method).map(([, init]) => JSON.parse(init!.body as string))

// ---- Users ----

test('the users list shows each account with its roles and its state, and only leads elsewhere', async () => {
  open('#/users', {
    'GET /api/users': ok([
      me,
      user(),
      user({ id: 'u2', username: 'jdiaz', name: 'Juan Díaz', isLocked: true, roles: [] }),
      user({ id: 'u3', username: 'mlopez', name: 'Mar López', mustChangePassword: true }),
      user({ id: 'u4', username: 'old', name: 'Old One', isActive: false }),
    ]),
  })

  const rows = (await screen.findAllByRole('row')).slice(1).map((row) => within(row).getAllByRole('cell').slice(0, 4).map((cell) => cell.textContent))

  expect(rows).toEqual([
    ['admin', 'Ana Admin', 'Administrador', 'Activa'],
    ['rsoto', 'Rosa Soto', 'Technician', 'Activa'],
    ['jdiaz', 'Juan Díaz', 'Sin roles', 'Bloqueada'],
    ['mlopez', 'Mar López', 'Technician', 'Temporal'],
    ['old', 'Old One', 'Technician', 'Inactiva'],
  ])
  expect(screen.getByRole('link', { name: 'rsoto' })).toHaveAttribute('href', '#/users/u1')
  expect(screen.getByRole('link', { name: 'Nuevo usuario' })).toHaveAttribute('href', '#/users/new')
  expect(screen.queryByRole('textbox')).not.toBeInTheDocument()
})

// ---- The actions of each row ----

const rowOf = (username: string) => screen.getByRole('link', { name: username }).closest('tr')!
const menuOf = async (name: string) => {
  await userEvent.click(screen.getByRole('button', { name: `Más acciones de ${name}` }))
  return within(document.querySelector('.menu')!)
}
const locked = user({ id: 'u2', username: 'jdiaz', name: 'Juan Díaz', isLocked: true })
const inactive = user({ id: 'u4', username: 'old', name: 'Old One', isActive: false })

test('each row offers to edit and a menu with what fits its state; the own account offers nothing', async () => {
  open('#/users', { 'GET /api/users': ok([me, user(), locked, inactive]) })
  await screen.findAllByRole('row')

  expect(screen.getAllByRole('columnheader').map((th) => th.textContent)).toEqual(['Usuario', 'Nombre completo', 'Roles', 'Estado', 'Acciones'])
  expect(within(rowOf('admin')).getByText('Tu cuenta')).toBeInTheDocument()
  expect(within(rowOf('admin')).queryByRole('button')).not.toBeInTheDocument()
  expect(within(rowOf('admin')).queryByRole('link', { name: /Editar/ })).not.toBeInTheDocument()
  expect(within(rowOf('rsoto')).getByRole('link', { name: 'Editar a Rosa Soto' })).toHaveAttribute('href', '#/users/u1')
  expect(document.querySelector('.menu')).toBeNull()

  const items = (menu: ReturnType<typeof within>) => [...menu.getAllByRole('link'), ...menu.getAllByRole('button')].map((item) => item.textContent)
  expect(items(await menuOf('Rosa Soto'))).toEqual(['Poner contraseña temporal', 'Desactivar cuenta'])
  await userEvent.keyboard('{Escape}')
  expect(document.querySelector('.menu')).toBeNull()
  expect(screen.getByRole('button', { name: 'Más acciones de Rosa Soto' })).toHaveFocus()

  expect(items(await menuOf('Juan Díaz'))).toEqual(['Poner contraseña temporal', 'Desbloquear', 'Desactivar cuenta'])
  await userEvent.click(document.body)
  expect(document.querySelector('.menu')).toBeNull()

  expect(items(await menuOf('Old One'))).toEqual(['Poner contraseña temporal', 'Reactivar cuenta'])
})

test('the menu of a row closes when the cursor leaves it with the tab key, and the cursor goes to the next row', async () => {
  open('#/users', { 'GET /api/users': ok([me, user(), locked]) })
  await screen.findAllByRole('row')

  const menu = await menuOf('Rosa Soto')
  await userEvent.tab()
  await userEvent.tab()
  expect(menu.getByRole('button', { name: 'Desactivar cuenta' })).toHaveFocus()
  await userEvent.tab()

  expect(document.querySelector('.menu')).toBeNull()
  expect(within(rowOf('jdiaz')).getByRole('link', { name: 'jdiaz' })).toHaveFocus()
})

test('the menu of the last row, with nothing after it, closes as soon as the cursor is back on the page', async () => {
  open('#/users', { 'GET /api/users': ok([me, user()]) })
  await screen.findAllByRole('row')

  await menuOf('Rosa Soto')
  // Out to the bar of the browser: the page is only told that the cursor is nowhere in it.
  act(() => (document.activeElement as HTMLElement).blur())
  act(() => screen.getByRole('searchbox').focus())

  expect(document.querySelector('.menu')).toBeNull()
})

test('an action of the list the server refuses keeps the cursor: on its confirmation, or on the menu it was chosen from', async () => {
  open('#/users', { 'GET /api/users': ok([me, user(), locked]), 'PATCH /api/users/u1': rejected('internal'), 'PATCH /api/users/u2': rejected('internal') })
  await screen.findAllByRole('row')

  await userEvent.click((await menuOf('Rosa Soto')).getByRole('button', { name: 'Desactivar cuenta' }))
  const confirm = screen.getByRole('button', { name: 'Sí, desactivar' })
  confirm.focus()
  await userEvent.keyboard('{Enter}')
  expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo guardar')
  expect(confirm).toHaveFocus()

  ;(await menuOf('Juan Díaz')).getByRole('button', { name: 'Desbloquear' }).focus()
  await userEvent.keyboard('{Enter}')
  expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo guardar')
  expect(screen.getByRole('button', { name: 'Más acciones de Juan Díaz' })).toHaveFocus()
})

test('while an account is being created the steps do not move on', async () => {
  const fetchMock = open('#/users/new', { 'GET /api/users/roles': ok(assignable), 'POST /api/users': () => new Promise(() => {}) })
  await userEvent.type(await screen.findByLabelText(/^Nombre/), 'Rosa')
  await userEvent.type(screen.getByLabelText(/Apellido paterno/), 'Soto')
  await userEvent.type(screen.getByLabelText(/^Usuario/), 'rsoto')
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
  await userEvent.type(screen.getByLabelText(/Contraseña temporal/), 'Temporal-1234')
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
  readTheReview()
  await userEvent.click(screen.getByRole('button', { name: 'Crear cuenta' }))
  expect(sent(fetchMock, 'POST', '/api/users')).toHaveLength(1)

  await userEvent.click(screen.getByRole('button', { name: 'Anterior' }))
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
  expect(screen.getByText('Paso 3 de 4')).toBeInTheDocument()
})

test('unlocking from the list takes one click and the row shows it', async () => {
  const fetchMock = open('#/users', { 'GET /api/users': ok([me, locked]), 'PATCH /api/users/u2': ok({ ...locked, isLocked: false }) })
  await screen.findAllByRole('row')
  expect(within(rowOf('jdiaz')).getByText('Bloqueada')).toBeInTheDocument()

  await userEvent.click((await menuOf('Juan Díaz')).getByRole('button', { name: 'Desbloquear' }))

  expect(await screen.findByRole('status')).toHaveTextContent('Hecho.')
  expect(within(rowOf('jdiaz')).getByText('Activa')).toBeInTheDocument()
  expect(sent(fetchMock, 'PATCH', '/api/users/u2')).toEqual([{ unlock: true }])
  expect(document.querySelector('.menu')).toBeNull()
})

test('deactivating from the list asks in the same row, and cancelling sends nothing', async () => {
  const fetchMock = open('#/users', { 'GET /api/users': ok([me, user()]), 'PATCH /api/users/u1': ok(user({ isActive: false })) })
  await screen.findAllByRole('row')

  await userEvent.click((await menuOf('Rosa Soto')).getByRole('button', { name: 'Desactivar cuenta' }))
  const asking = within(rowOf('rsoto')).getByRole('group', { name: '¿Desactivar la cuenta de Rosa Soto?' })
  expect(asking).toHaveTextContent('¿Desactivar?')
  await userEvent.click(within(asking).getByRole('button', { name: 'Cancelar' }))
  expect(sent(fetchMock, 'PATCH', '/api/users/u1')).toEqual([])
  expect(within(rowOf('rsoto')).getByRole('link', { name: 'Editar a Rosa Soto' })).toBeInTheDocument()

  await userEvent.click((await menuOf('Rosa Soto')).getByRole('button', { name: 'Desactivar cuenta' }))
  await userEvent.click(within(rowOf('rsoto')).getByRole('button', { name: 'Sí, desactivar' }))

  expect(await within(rowOf('rsoto')).findByText('Inactiva')).toBeInTheDocument()
  expect(sent(fetchMock, 'PATCH', '/api/users/u1')).toEqual([{ is_active: false }])
})

test('reactivating from the list takes one click', async () => {
  const fetchMock = open('#/users', { 'GET /api/users': ok([me, inactive]), 'PATCH /api/users/u4': ok({ ...inactive, isActive: true }) })
  await screen.findAllByRole('row')

  await userEvent.click((await menuOf('Old One')).getByRole('button', { name: 'Reactivar cuenta' }))

  expect(await within(rowOf('old')).findByText('Activa')).toBeInTheDocument()
  expect(sent(fetchMock, 'PATCH', '/api/users/u4')).toEqual([{ is_active: true }])
})

test('an action the server refuses is said over the list and the row stays as it was', async () => {
  open('#/users', { 'GET /api/users': ok([me, user()]), 'PATCH /api/users/u1': rejected('own_account') })
  await screen.findAllByRole('row')

  await userEvent.click((await menuOf('Rosa Soto')).getByRole('button', { name: 'Desactivar cuenta' }))
  await userEvent.click(within(rowOf('rsoto')).getByRole('button', { name: 'Sí, desactivar' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('Es tu propia cuenta')
  expect(within(rowOf('rsoto')).getByText('Activa')).toBeInTheDocument()
})

test('the row of the system account carries its name and its legend, and no action', async () => {
  open('#/users', { 'GET /api/users': ok([me, user(), system]) })
  await screen.findAllByRole('row')

  const row = within(rowOf('system'))
  expect(row.getAllByText('Cuenta de sistema')).toHaveLength(2)
  expect(row.getByText('Administrador')).toBeInTheDocument()
  expect(row.queryByRole('button')).not.toBeInTheDocument()
  expect(row.getAllByRole('link')).toHaveLength(1)
})

test('the screen of the system account shows it and offers nothing to do', async () => {
  open('#/users/sys', { 'GET /api/users': ok([me, user(), system]), 'GET /api/users/roles': ok(assignable) })

  expect(await screen.findByRole('heading', { name: 'Cuenta de sistema' })).toBeInTheDocument()
  expect(screen.getByText('system')).toBeInTheDocument()
  expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
  expect(screen.queryByRole('button', { name: /Desactivar|temporal|Guardar|Desbloquear/ })).not.toBeInTheDocument()
})

test('the temporary password of the menu leads to the account with its form open; the list asks for no password', async () => {
  open('#/users', { 'GET /api/users': ok([me, user()]), 'GET /api/users/roles': ok(assignable) })
  await screen.findAllByRole('row')

  const link = (await menuOf('Rosa Soto')).getByRole('link', { name: 'Poner contraseña temporal' })
  expect(link).toHaveAttribute('href', '#/users/u1/password')
  expect(screen.queryByLabelText('Contraseña temporal')).not.toBeInTheDocument()
  await userEvent.click(link)

  expect(await screen.findByRole('heading', { name: 'Rosa Soto' })).toBeInTheDocument()
  expect(screen.getByLabelText('Contraseña temporal')).toBeInTheDocument()
})

test('a new account is asked in four steps and created only when the review is confirmed', async () => {
  const fetchMock = open('#/users/new', {
    'GET /api/users/roles': ok(assignable),
    'POST /api/users': ok(user({ mustChangePassword: true })),
  })

  await userEvent.type(await screen.findByLabelText('Nombre'), 'Rosa')
  await userEvent.type(screen.getByLabelText('Apellido paterno'), 'Soto')
  await userEvent.type(screen.getByLabelText('Apellido materno (opcional)'), 'Díaz')
  await userEvent.type(screen.getByLabelText('Usuario'), 'rsoto')
  expect(screen.getByText('Paso 1 de 4')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))

  await userEvent.click(screen.getByRole('checkbox', { name: 'Technician' }))
  expect(screen.getByText(/Puede quedar sin roles/)).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))

  await userEvent.type(screen.getByLabelText('Contraseña temporal'), 'Tempor4l')
  expect(screen.getByText('Un número').closest('li')).toHaveClass('kept')
  expect(screen.getByText('Un símbolo').closest('li')).not.toHaveClass('kept')
  await userEvent.type(screen.getByLabelText('Contraseña temporal'), '!')
  expect(screen.getByText('Un símbolo').closest('li')).toHaveClass('kept')
  await userEvent.click(screen.getByRole('button', { name: 'Anterior' }))
  expect(screen.getByRole('checkbox', { name: 'Technician' })).toBeChecked()
  await userEvent.click(screen.getByRole('button', { name: 'Anterior' }))
  expect(screen.getByLabelText('Nombre')).toHaveValue('Rosa')
  expect(screen.getByLabelText('Apellido paterno')).toHaveValue('Soto')
  expect(screen.getByLabelText('Apellido materno (opcional)')).toHaveValue('Díaz')
  expect(screen.getByLabelText('Usuario')).toHaveValue('rsoto')
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
  expect(screen.getByRole('checkbox', { name: 'Technician' })).toBeChecked()
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
  expect(screen.getByLabelText('Contraseña temporal')).toHaveValue('Tempor4l!')
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))

  expect(within(screen.getByRole('list', { name: 'Pasos' })).getAllByRole('listitem')[3]).toHaveAttribute('aria-current', 'step')
  // The review shows who and with what roles, and never the password.
  expect(document.body).not.toHaveTextContent('Tempor4l!')
  expect(screen.getByText('Rosa Soto Díaz')).toBeInTheDocument()
  expect(sent(fetchMock, 'POST', '/api/users')).toEqual([])
  readTheReview()
  await userEvent.click(screen.getByRole('button', { name: 'Crear cuenta' }))

  expect(await screen.findByRole('status')).toHaveTextContent('Díctale a Rosa Soto su usuario, rsoto')
  expect(sent(fetchMock, 'POST', '/api/users')).toEqual([{ given_name: 'Rosa', first_surname: 'Soto', second_surname: 'Díaz', username: 'rsoto', password: 'Tempor4l!', roles: ['r-tech'] }])
  expect(screen.getByRole('link', { name: 'Volver a la lista' })).toHaveAttribute('href', '#/users')
})

test('the review of a new account takes the cursor, and a double click on the step before does not create it', async () => {
  const fetchMock = open('#/users/new', { 'GET /api/users/roles': ok(assignable), 'POST /api/users': ok(user({ mustChangePassword: true })) })
  const created = () => fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')

  await userEvent.type(await screen.findByLabelText('Nombre'), 'Rosa')
  await userEvent.type(screen.getByLabelText('Apellido paterno'), 'Soto')
  await userEvent.type(screen.getByLabelText('Usuario'), 'rsoto')
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
  await userEvent.type(screen.getByLabelText('Contraseña temporal'), 'Tempor4l!')

  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
  await waitFor(() => expect(screen.getByRole('heading', { name: 'Revisa antes de crear' })).toHaveFocus())
  await userEvent.click(screen.getByRole('button', { name: 'Anterior' }))

  // The second click of a double click lands on the button that creates: it does nothing yet.
  await userEvent.dblClick(screen.getByRole('button', { name: 'Siguiente' }))
  await userEvent.click(screen.getByRole('button', { name: 'Crear cuenta' }))
  expect(created()).toHaveLength(0)

  readTheReview()
  await userEvent.click(screen.getByRole('button', { name: 'Crear cuenta' }))
  await waitFor(() => expect(created()).toHaveLength(1))
})

test('leaving the new account halfway goes back to the list and creates nothing', async () => {
  const fetchMock = open('#/users/new', {
    'GET /api/users/roles': ok(assignable),
    'GET /api/users': ok([me]),
    'POST /api/users': ok(user()),
  })

  await userEvent.type(await screen.findByLabelText('Nombre'), 'Rosa')
  await userEvent.type(screen.getByLabelText('Apellido paterno'), 'Soto')
  await userEvent.type(screen.getByLabelText('Usuario'), 'rsoto')
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
  await userEvent.click(screen.getByRole('checkbox', { name: 'Technician' }))
  await userEvent.click(screen.getByRole('link', { name: 'Cancelar' }))

  expect(await screen.findByRole('link', { name: 'Nuevo usuario' })).toBeInTheDocument()
  expect(screen.queryByText(/Paso \d de 4/)).not.toBeInTheDocument()
  expect(sent(fetchMock, 'POST', '/api/users')).toEqual([])
})

test('a rejection of a field no step asked for leaves the new account on its review', async () => {
  open('#/users/new', { 'GET /api/users/roles': ok(assignable), 'POST /api/users': rejected('validation', [{ field: 'constructor', code: 'required' }]) })
  const forward = () => userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))

  await userEvent.type(await screen.findByLabelText('Nombre'), 'Rosa')
  await userEvent.type(screen.getByLabelText('Apellido paterno'), 'Soto')
  await userEvent.type(screen.getByLabelText('Usuario'), 'rsoto')
  await forward()
  await forward()
  await userEvent.type(screen.getByLabelText('Contraseña temporal'), 'Tempor4l!')
  await forward()
  readTheReview()
  await userEvent.click(screen.getByRole('button', { name: 'Crear cuenta' }))

  expect(await screen.findByRole('alert')).toBeInTheDocument()
  expect(screen.getByText('Paso 4 de 4')).toBeInTheDocument()
})

test('a new account that could not be saved keeps saying so when going back a step', async () => {
  open('#/users/new', { 'GET /api/users/roles': ok(assignable), 'POST /api/users': () => { throw new TypeError('dead network') } })
  const forward = () => userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))

  await userEvent.type(await screen.findByLabelText('Nombre'), 'Rosa')
  await userEvent.type(screen.getByLabelText('Apellido paterno'), 'Soto')
  await userEvent.type(screen.getByLabelText('Usuario'), 'rsoto')
  await forward()
  await forward()
  await userEvent.type(screen.getByLabelText('Contraseña temporal'), 'Tempor4l!')
  await forward()
  readTheReview()
  await userEvent.click(screen.getByRole('button', { name: 'Crear cuenta' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo guardar')
  await userEvent.click(screen.getByRole('button', { name: 'Anterior' }))
  expect(screen.getByText('Paso 3 de 4')).toBeInTheDocument()
  expect(screen.getByRole('alert')).toHaveTextContent('No se pudo guardar')
})

test('a rejected new account goes back to the step of what was rejected, with what was typed', async () => {
  open('#/users/new', {
    'GET /api/users/roles': ok(assignable),
    'POST /api/users': rejected('validation', [
      { field: 'first_surname', code: 'too_long', maxLength: 100 },
      { field: 'username', code: 'taken' },
      { field: 'password', code: 'missing_symbol' },
    ]),
  })

  await userEvent.type(await screen.findByLabelText('Nombre'), 'Rosa')
  await userEvent.type(screen.getByLabelText('Apellido paterno'), 'Soto')
  await userEvent.type(screen.getByLabelText('Usuario'), 'rsoto')
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
  await userEvent.type(screen.getByLabelText('Contraseña temporal'), 'Tempor4l')
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
  readTheReview()
  await userEvent.click(screen.getByRole('button', { name: 'Crear cuenta' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('Hay datos por corregir.')
  const username = screen.getByLabelText('Usuario')
  expect(username).toHaveValue('rsoto')
  expect(username).toBeInvalid()
  expect(username).toHaveAccessibleDescription(/Ya existe; elige otro\./)
  expect(screen.getByLabelText('Apellido paterno')).toHaveAccessibleDescription('Máximo 100 caracteres.')
  expect(screen.getByLabelText('Nombre')).toHaveValue('Rosa')
})

test('a new account does not leave a step with something required empty, and the roles step asks for nothing', async () => {
  const fetchMock = open('#/users/new', { 'GET /api/users/roles': ok(assignable) })
  const forward = () => userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))

  // With everything empty, what carries the asterisk is exactly what is asked for.
  await screen.findByLabelText('Nombre')
  await forward()
  expect(markedAndAsked()[0]).toEqual(markedAndAsked()[1])

  await userEvent.type(screen.getByLabelText('Nombre'), 'Rosa')
  expect(screen.getByLabelText('Usuario')).toBeRequired()
  expect(screen.getByLabelText('Apellido materno (opcional)')).not.toBeRequired()
  await forward()

  expect(screen.getByText('Paso 1 de 4')).toBeInTheDocument()
  expect(screen.getByLabelText('Apellido paterno')).toHaveAccessibleDescription('Este dato es obligatorio.')
  expect(screen.getByLabelText('Apellido paterno')).toHaveFocus()
  expect(screen.getByLabelText('Usuario')).toBeInvalid()
  expect(screen.getByLabelText('Nombre')).not.toBeInvalid()
  expect(screen.getByRole('alert')).toHaveTextContent('Hay datos por corregir.')

  // With only the username missing, the step stays, marks it alone and the cursor goes to it.
  await userEvent.type(screen.getByLabelText('Apellido paterno'), 'Soto')
  await forward()
  expect(screen.getByText('Paso 1 de 4')).toBeInTheDocument()
  expect(screen.getByLabelText('Apellido paterno')).not.toBeInvalid()
  expect(screen.getByLabelText('Usuario')).toHaveAccessibleDescription(/Este dato es obligatorio\./)
  expect(screen.getByLabelText('Usuario')).toHaveFocus()
  expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(0)
  await userEvent.type(screen.getByLabelText('Usuario'), 'rsoto')
  await forward()
  expect(screen.getByText('Paso 2 de 4')).toBeInTheDocument()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()

  await forward()
  expect(screen.getByText('Paso 3 de 4')).toBeInTheDocument()
  await forward()
  expect(screen.getByText('Paso 3 de 4')).toBeInTheDocument()
  expect(screen.getByLabelText('Contraseña temporal')).toHaveAccessibleDescription(/Este dato es obligatorio\./)
  expect(markedAndAsked()[0]).toEqual(markedAndAsked()[1])
  expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(0)

  // Going back leaves no notice behind with nothing marked.
  await userEvent.click(screen.getByRole('button', { name: 'Anterior' }))
  expect(screen.getByText('Paso 2 de 4')).toBeInTheDocument()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
})

test('a role without a name is not sent', async () => {
  const roles = open('#/roles/new', { 'GET /api/roles': ok([admin]), 'GET /api/permissions': ok(catalog) })
  expect(await screen.findByLabelText('Nombre')).toBeRequired()
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))
  expect(screen.getByLabelText('Nombre')).toHaveAccessibleDescription('Este dato es obligatorio.')
  expect(screen.getByLabelText('Nombre')).toHaveFocus()
  expect(markedAndAsked()[0]).toEqual(markedAndAsked()[1])
  expect(roles.mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(0)

  // With the last mark goes the notice of the form.
  await userEvent.type(screen.getByLabelText('Nombre'), 'Desk')
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
})

test('a temporary password left empty is not sent', async () => {
  const fetchMock = open('#/users/u1', { 'GET /api/users': ok([me, user()]), 'GET /api/users/roles': ok(assignable) })

  await userEvent.click(await screen.findByRole('button', { name: 'Poner contraseña temporal' }))
  const password = screen.getByLabelText('Contraseña temporal')
  expect(password).toBeRequired()
  await userEvent.type(password, '  ')
  await userEvent.click(screen.getByRole('button', { name: 'Poner contraseña temporal' }))

  expect(password).toHaveAccessibleDescription(/Este dato es obligatorio\./)
  expect(password).toHaveFocus()
  expect(markedAndAsked()[0]).toEqual(markedAndAsked()[1])
  expect(sent(fetchMock, 'PATCH', '/api/users/u1')).toEqual([])

  // With the last mark goes the notice; and cancelling forgets what was typed and leaves no notice.
  await userEvent.type(password, 'Temporal-1')
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  await userEvent.clear(password)
  await userEvent.click(screen.getByRole('button', { name: 'Poner contraseña temporal' }))
  expect(screen.getByRole('alert')).toBeInTheDocument()
  await userEvent.type(password, 'Temporal-1')
  await userEvent.click(screen.getByRole('button', { name: 'Cancelar' }))
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Poner contraseña temporal' }))
  expect(screen.getByLabelText('Contraseña temporal')).toHaveValue('')
})

test('the roles of an account are changed from its own screen', async () => {
  const fetchMock = open('#/users/u1', {
    'GET /api/users': ok([me, user()]),
    'GET /api/users/roles': ok(assignable),
    'PATCH /api/users/u1': ok(user({ roles: [{ id: 'r-req', name: 'Requester' }] })),
  })

  expect(await screen.findByRole('heading', { name: 'Rosa Soto' })).toBeInTheDocument()
  expect(screen.getByRole('checkbox', { name: 'Technician' })).toBeChecked()
  await userEvent.click(screen.getByRole('checkbox', { name: 'Technician' }))
  await userEvent.click(screen.getByRole('checkbox', { name: 'Requester' }))
  await userEvent.click(screen.getByRole('button', { name: 'Guardar roles' }))

  expect(await screen.findByRole('status')).toHaveTextContent('Hecho.')
  expect(sent(fetchMock, 'PATCH', '/api/users/u1')).toEqual([{ roles: ['r-req'] }])
  expect(screen.getByRole('checkbox', { name: 'Requester' })).toBeChecked()
})

test('deactivating an account asks first, and cancelling sends nothing', async () => {
  const fetchMock = open('#/users/u1', {
    'GET /api/users': ok([me, user()]),
    'GET /api/users/roles': ok(assignable),
    'PATCH /api/users/u1': ok(user({ isActive: false })),
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Desactivar cuenta' }))
  expect(screen.getByRole('group', { name: '¿Desactivar la cuenta de Rosa Soto?' })).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Cancelar' }))
  expect(sent(fetchMock, 'PATCH', '/api/users/u1')).toEqual([])

  await userEvent.click(screen.getByRole('button', { name: 'Desactivar cuenta' }))
  await userEvent.click(screen.getByRole('button', { name: 'Sí, desactivar' }))

  expect(await screen.findByRole('button', { name: 'Reactivar cuenta' })).toBeInTheDocument()
  expect(sent(fetchMock, 'PATCH', '/api/users/u1')).toEqual([{ is_active: false }])
  expect(screen.getByText('Inactiva')).toBeInTheDocument()
})

test('a locked account is unlocked, and a temporary password is set in sight with its rules', async () => {
  let answer: unknown = ok(user({ isLocked: false }))
  const fetchMock = open('#/users/u1', {
    'GET /api/users': ok([me, user({ isLocked: true })]),
    'GET /api/users/roles': ok(assignable),
    'PATCH /api/users/u1': () => answer,
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Desbloquear' }))
  await screen.findByRole('status')
  expect(screen.queryByRole('button', { name: 'Desbloquear' })).not.toBeInTheDocument()

  answer = rejected('validation', [{ field: 'password', code: 'missing_digit' }])
  await userEvent.click(screen.getByRole('button', { name: 'Poner contraseña temporal' }))
  const password = screen.getByLabelText('Contraseña temporal')
  expect(password).toHaveAttribute('type', 'text')
  await userEvent.type(password, 'Temporal!')
  await userEvent.click(screen.getByRole('button', { name: 'Poner contraseña temporal' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('Hay datos por corregir.')
  expect(screen.getByText('Un número').closest('li')).toHaveClass('broken')

  answer = ok(user({ mustChangePassword: true }))
  await userEvent.type(screen.getByLabelText('Contraseña temporal'), '9')
  await userEvent.click(screen.getByRole('button', { name: 'Poner contraseña temporal' }))

  expect(await screen.findByText('Temporal')).toBeInTheDocument()
  expect(sent(fetchMock, 'PATCH', '/api/users/u1')).toEqual([{ unlock: true }, { password: 'Temporal!' }, { password: 'Temporal!9' }])
})

test('the own account offers no action', async () => {
  open('#/users/me', { 'GET /api/users': ok([me, user()]), 'GET /api/users/roles': ok(assignable) })

  expect(await screen.findByText(/Es tu propia cuenta/)).toBeInTheDocument()
  expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
  expect(screen.queryByRole('button', { name: /Desactivar|temporal|Guardar/ })).not.toBeInTheDocument()
})

test('the only person who is administrator can be deactivated: the system account stays', async () => {
  const fetchMock = open('#/users/u1', {
    // Whoever asks has the Users view and is no administrator: u1 is the only person who is.
    'GET /api/users': ok([user({ id: 'me', username: 'keeper', name: 'Kim Keeper' }), user({ roles: [{ id: 'r-admin', name: 'core.administrator' }] }), system]),
    'GET /api/users/roles': ok(assignable),
    'PATCH /api/users/u1': ok(user({ isActive: false })),
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Desactivar cuenta' }))
  await userEvent.click(screen.getByRole('button', { name: 'Sí, desactivar' }))

  expect(await screen.findByText('Inactiva')).toBeInTheDocument()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  expect(sent(fetchMock, 'PATCH', '/api/users/u1')).toEqual([{ is_active: false }])
})

// ---- Roles ----

test('the roles list shows origin, state and what each one grants', async () => {
  open('#/roles', { 'GET /api/roles': ok([admin, technician, role({ isActive: false })]), 'GET /api/permissions': ok(catalog) })

  const rows = (await screen.findAllByRole('row')).slice(1).map((row) => within(row).getAllByRole('cell').map((cell) => cell.textContent))

  expect(rows).toEqual([
    ['Administrador', 'Del sistema', 'Activo', 'Todo'],
    ['Technician', 'De fábrica', 'Activo', 'Request (Ver: Todos, Dar de alta)'],
    ['Desk', 'Propio', 'Inactivo', 'Nada'],
  ])
  expect(screen.getByRole('link', { name: 'Nuevo rol' })).toHaveAttribute('href', '#/roles/new')
})

test('the permissions are drawn from the catalog, and marking create marks seeing the own ones', async () => {
  const fetchMock = open('#/roles/new', {
    'GET /api/roles': ok([admin]),
    'GET /api/permissions': ok(catalog),
    'POST /api/roles': ok(role({ permissions: [{ key: 'sample.request.read', scope: 'own' }, { key: 'sample.request.create', scope: 'all' }] })),
  })

  await userEvent.type(await screen.findByLabelText('Nombre'), 'Desk')
  const see = within(screen.getByRole('group', { name: 'Request: Ver' }))
  expect(see.getByRole('radio', { name: 'No' })).toBeChecked()
  await userEvent.click(screen.getByRole('checkbox', { name: /Request: Dar de alta/ }))

  expect(see.getByRole('radio', { name: 'Solo los propios' })).toBeChecked()
  expect(screen.getByRole('checkbox', { name: /^Usuarios/ })).toHaveAccessibleName(/puede nombrar administradores/)
  expect(screen.getByRole('checkbox', { name: 'Roles' })).toBeInTheDocument()
  expect(screen.getByRole('checkbox', { name: 'Ajustes de acceso' })).toBeInTheDocument()

  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  // Once created, the screen is the one of the new role.
  await waitFor(() => expect(window.location.hash).toBe('#/roles/r-own'))
  expect(sent(fetchMock, 'POST', '/api/roles')).toEqual([
    { name: 'Desk', permissions: [{ key: 'sample.request.read', scope: 'own' }, { key: 'sample.request.create', scope: 'all' }] },
  ])
})

test('a document added to the catalog shows up in the editor without touching the interface', async () => {
  const wider: PermissionCatalog = {
    ...catalog,
    packages: [
      ...catalog.packages,
      { name: 'stock', label: 'Stock', documents: [{ key: 'stock.item', label: 'Item', read: 'stock.item.read', create: 'stock.item.create', update: 'stock.item.update', history: 'stock.item.history' }] },
    ],
  }
  open('#/roles/new', { 'GET /api/roles': ok([admin]), 'GET /api/permissions': ok(wider) })

  expect(await screen.findByRole('group', { name: 'Item: Ver' })).toBeInTheDocument()
  expect(screen.getByRole('region', { name: 'Stock' })).toContainElement(screen.getByRole('checkbox', { name: /Item: Dar de alta/ }))
  expect(screen.getByRole('group', { name: 'Request: Ver' })).toBeInTheDocument()
})

test('a catalog is offered like any document, without the scope of the own ones, and marking an action marks seeing all', async () => {
  const withCatalog: PermissionCatalog = {
    ...catalog,
    packages: [{
      ...catalog.packages[0]!,
      documents: [
        ...catalog.packages[0]!.documents,
        { key: 'sample.kind', label: 'Kind', read: 'sample.kind.read', create: 'sample.kind.create', update: 'sample.kind.update', history: 'sample.kind.history', readOwn: false },
      ],
    }],
  }
  const fetchMock = open('#/roles/new', {
    'GET /api/roles': ok([admin]), 'GET /api/permissions': ok(withCatalog), 'POST /api/roles': ok(role({ id: 'r-new', name: 'Kinds' })),
  })

  const see = within(await screen.findByRole('group', { name: 'Kind: Ver' }))
  expect(see.getAllByRole('radio').map((radio) => (radio as HTMLInputElement).labels![0]!.textContent)).toEqual(['No', 'Todos'])
  // Any other document keeps its three.
  expect(within(screen.getByRole('group', { name: 'Request: Ver' })).getAllByRole('radio')).toHaveLength(3)

  await userEvent.type(screen.getByLabelText(/Nombre/), 'Kinds')
  await userEvent.click(screen.getByRole('checkbox', { name: /Kind: Modificar/ }))

  expect(see.getByRole('radio', { name: 'Todos' })).toBeChecked()
  // Nothing is said of the own ones where there are none.
  expect(screen.getByRole('checkbox', { name: /Kind: Modificar/ }).closest('label')).not.toHaveTextContent('propios')

  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  await waitFor(() => expect(sent(fetchMock, 'POST', '/api/roles')).toEqual([
    { name: 'Kinds', permissions: [{ key: 'sample.kind.read', scope: 'all' }, { key: 'sample.kind.update', scope: 'all' }] },
  ]))
})

test('a document that takes a conversation offers the permission to comment, which marks seeing the own ones', async () => {
  const talking: PermissionCatalog = {
    ...catalog,
    packages: [{
      ...catalog.packages[0]!,
      documents: [
        { ...catalog.packages[0]!.documents[0]!, comment: 'sample.request.comment' },
        { key: 'sample.memo', label: 'Memo', read: 'sample.memo.read', create: 'sample.memo.create', update: 'sample.memo.update', history: 'sample.memo.history', comment: null },
      ],
    }],
  }
  const fetchMock = open('#/roles/new', {
    'GET /api/roles': ok([admin]),
    'GET /api/permissions': ok(talking),
    'POST /api/roles': ok(role({ permissions: [{ key: 'sample.request.read', scope: 'own' }, { key: 'sample.request.comment', scope: 'all' }] })),
  })

  await userEvent.type(await screen.findByLabelText('Nombre'), 'Desk')
  const comment = screen.getByRole('checkbox', { name: /Request: Comentar/ })
  expect(comment).toHaveAccessibleName(/Comentar exige poder ver, al menos los propios\./)
  // Nothing to comment in a document that takes no conversation.
  expect(screen.queryByRole('checkbox', { name: /Memo: Comentar/ })).not.toBeInTheDocument()

  const see = within(screen.getByRole('group', { name: 'Request: Ver' }))
  await userEvent.click(comment)
  expect(see.getByRole('radio', { name: 'Solo los propios' })).toBeChecked()
  // Taking seeing away takes commenting away too.
  await userEvent.click(see.getByRole('radio', { name: 'No' }))
  expect(comment).not.toBeChecked()
  await userEvent.click(comment)
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  await waitFor(() => expect(window.location.hash).toBe('#/roles/r-own'))
  expect(sent(fetchMock, 'POST', '/api/roles')).toEqual([
    { name: 'Desk', permissions: [{ key: 'sample.request.read', scope: 'own' }, { key: 'sample.request.comment', scope: 'all' }] },
  ])
})

test('taking seeing away takes creating away', async () => {
  const fetchMock = open('#/roles/r-tech', {
    'GET /api/roles': ok([admin, technician]),
    'GET /api/permissions': ok(catalog),
    'PATCH /api/roles/r-tech': ok({ ...technician, permissions: [] }),
  })

  const see = within(await screen.findByRole('group', { name: 'Request: Ver' }))
  expect(see.getByRole('radio', { name: 'Todos' })).toBeChecked()
  await userEvent.click(see.getByRole('radio', { name: 'No' }))

  expect(screen.getByRole('checkbox', { name: /Request: Dar de alta/ })).not.toBeChecked()
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))
  await screen.findByRole('status')
  expect(sent(fetchMock, 'PATCH', '/api/roles/r-tech')).toEqual([{ name: 'Technician', permissions: [] }])
})

test('a rejected role says what is wrong on its field', async () => {
  open('#/roles/new', {
    'GET /api/roles': ok([admin]),
    'GET /api/permissions': ok(catalog),
    'POST /api/roles': rejected('validation', [{ field: 'name', code: 'taken' }]),
  })

  await userEvent.type(await screen.findByLabelText('Nombre'), 'Desk')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('Hay datos por corregir.')
  expect(screen.getByLabelText('Nombre')).toHaveAccessibleDescription('Ya existe; elige otro.')
})

test('the administrator role shows read-only', async () => {
  open('#/roles/r-admin', { 'GET /api/roles': ok([admin]), 'GET /api/permissions': ok(catalog) })

  expect(await screen.findByText(/concede todo y no se puede editar/)).toBeInTheDocument()
  expect(screen.getByRole('heading', { name: 'Administrador' })).toBeInTheDocument()
  expect(screen.queryByRole('textbox', { name: 'Nombre' })).not.toBeInTheDocument()
  expect(screen.queryByRole('button', { name: /Guardar|Desactivar/ })).not.toBeInTheDocument()
})

test('a role is deactivated after confirming, and can be reactivated', async () => {
  const fetchMock = open('#/roles/r-tech', {
    'GET /api/roles': ok([admin, technician]),
    'GET /api/permissions': ok(catalog),
    'PATCH /api/roles/r-tech': ok({ ...technician, isActive: false }),
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Desactivar rol' }))
  expect(sent(fetchMock, 'PATCH', '/api/roles/r-tech')).toEqual([])
  await userEvent.click(screen.getByRole('button', { name: 'Sí, desactivar' }))

  expect(await screen.findByRole('button', { name: 'Reactivar rol' })).toBeInTheDocument()
  expect(sent(fetchMock, 'PATCH', '/api/roles/r-tech')).toEqual([{ is_active: false }])
})

// ---- Access settings ----

test('the access setting is shown as it is, changed and saved', async () => {
  const fetchMock = open('#/access-settings', {
    'GET /api/settings/access': ok({ allowMultipleSessions: true }),
    'PATCH /api/settings/access': ok({ allowMultipleSessions: false }),
  })

  const allow = await screen.findByRole('checkbox', { name: /Permitir varias sesiones a la vez/ })
  expect(allow).toBeChecked()
  expect(allow).toHaveAccessibleName(/aplica en la siguiente entrada/)
  await userEvent.click(allow)
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  expect(await screen.findByRole('status')).toHaveTextContent('Ajuste guardado.')
  expect(allow).not.toBeChecked()
  expect(sent(fetchMock, 'PATCH', '/api/settings/access')).toEqual([{ allow_multiple_sessions: false }])
})

test('a setting that could not be saved says so', async () => {
  open('#/access-settings', {
    'GET /api/settings/access': ok({ allowMultipleSessions: true }),
    'PATCH /api/settings/access': () => {
      throw new TypeError('Failed to fetch')
    },
  })

  await userEvent.click(await screen.findByRole('checkbox', { name: /Permitir varias sesiones/ }))
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo guardar.')
})

test('marking change or history marks seeing the own ones, and not seeing takes both away', async () => {
  const roles = open('#/roles/new', { 'GET /api/roles': ok([admin]), 'GET /api/permissions': ok(catalog), 'POST /api/roles': ok(role()) })

  await userEvent.type(await screen.findByRole('textbox', { name: 'Nombre' }), 'Desk')
  await userEvent.click(screen.getByRole('checkbox', { name: /Request: Modificar/ }))
  expect(screen.getByRole('radio', { name: 'Solo los propios' })).toBeChecked()

  await userEvent.click(screen.getByRole('radio', { name: 'No' }))
  expect(screen.getByRole('checkbox', { name: /Request: Modificar/ })).not.toBeChecked()

  await userEvent.click(screen.getByRole('checkbox', { name: /Request: Ver historial/ }))
  expect(screen.getByRole('radio', { name: 'Solo los propios' })).toBeChecked()
  await userEvent.click(screen.getByRole('checkbox', { name: /Request: Modificar/ }))
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  await waitFor(() => expect(roles.mock.calls.some(([url, init]) => url === '/api/roles' && init?.method === 'POST')).toBe(true))
  const body = JSON.parse(roles.mock.calls.find(([url, init]) => url === '/api/roles' && init?.method === 'POST')![1]!.body as string)
  expect(body.permissions).toEqual(expect.arrayContaining([
    { key: 'sample.request.read', scope: 'own' }, { key: 'sample.request.update', scope: 'all' }, { key: 'sample.request.history', scope: 'all' },
  ]))
  expect(body.permissions).toHaveLength(3)
})

test('marking the export of the change log marks its view, and taking the view away takes the export', async () => {
  open('#/roles/new', { 'GET /api/roles': ok([admin]), 'GET /api/permissions': ok(catalog) })

  const exporting = await screen.findByRole('checkbox', { name: /Exportar bitácora/ })
  const view = screen.getByRole('checkbox', { name: /^Bitácora/ })
  await userEvent.click(exporting)
  expect(view).toBeChecked()

  await userEvent.click(view)
  expect(exporting).not.toBeChecked()
  expect(view).not.toBeChecked()
})
