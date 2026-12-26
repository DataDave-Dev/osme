// SPDX-License-Identifier: LGPL-3.0-or-later
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import App from './App'
import type { DocumentDescription, DocumentRecord, FieldDescription, PermissionCatalog, Role, UserAccount } from './api'
import { getLanguage } from './messages'
import { account, frame, grants, ok, rejected, serve } from './test-helpers'

// Changing the language with a screen open: what the server names arrives again in the new one,
// and nothing of what the person typed or marked is lost (specs/traducciones).

const said = (es: string, en: string) => (getLanguage() === 'en' ? en : es)

const field = (name: string, label: string, type: FieldDescription['type'], rest: Partial<FieldDescription> = {}): FieldDescription => ({
  name, label, type, required: false, readOnly: false, maxLength: null, options: null, default: null, inList: true, ...rest,
})

const order = (): DocumentDescription => ({
  key: 'sample.order',
  label: said('Orden', 'Order'),
  package: 'sample',
  canUpdate: true,
  canComment: true,
  comments: true,
  fields: [
    field('title', said('Título', 'Title'), 'text', { required: true }),
    field('outcome', said('Resultado', 'Outcome'), 'long_text', { inList: false, requiredIn: ['done'], inCreate: false }),
    field('status', said('Estado', 'Status'), 'state', {
      readOnly: true,
      options: [{ value: 'draft', label: said('Borrador', 'Draft'), tone: 'info' }, { value: 'done', label: said('Hecha', 'Done'), tone: 'success' }],
    }),
  ],
  states: [
    { value: 'draft', label: said('Borrador', 'Draft'), tone: 'info', isInitial: true, isFinal: false },
    { value: 'done', label: said('Hecha', 'Done'), tone: 'success', isInitial: false, isFinal: false },
  ],
  transitions: [{ from: 'draft', to: 'done', label: said('Terminar', 'Finish') }],
})

const an = (over: Partial<DocumentRecord> = {}): DocumentRecord => ({ id: '1', version: 1, title: 'Paint the door', outcome: null, status: 'draft', ...over })

const RECORD = 'GET /api/docs/sample.order/1'

function open(hash: string, routes: Record<string, unknown>) {
  const fetchMock = serve({
    ...frame(account({ permissions: grants('sample.order.read', 'sample.order.create', 'sample.order.update', 'core.users', 'core.roles') })),
    'GET /api/meta': () => ok([{ key: 'sample.order', label: said('Orden', 'Order'), package: 'sample' }]),
    'GET /api/meta/sample.order': () => ok(order()),
    'GET /api/docs/sample.order/1/comments': ok({ items: [], hasMore: false }),
    'GET /api/docs/sample.order/1/attachments': ok([]),
    'GET /api/docs/sample.order/1/attachments?pending=true': ok([]),
    ...routes,
  })
  window.location.hash = hash
  render(<App />)
  return fetchMock
}

const toEnglish = async () => {
  await userEvent.click(screen.getByRole('button', { name: /Ana Admin/ }))
  await userEvent.click(screen.getByRole('button', { name: 'English' }))
}

const sent = (fetchMock: ReturnType<typeof serve>, method: string, url: string) =>
  fetchMock.mock.calls.filter(([to, init]) => to === url && init?.method === method).map(([, init]) => JSON.parse(init!.body as string))

test('a new record keeps what was typed when the language changes, and its labels arrive in the new one', async () => {
  open('#/sample.order/new', {})
  await userEvent.type(await screen.findByRole('textbox', { name: 'Título' }), 'Broken printer')

  await toEnglish()

  expect(await screen.findByRole('textbox', { name: 'Title' })).toHaveValue('Broken printer')
  expect(screen.getByRole('button', { name: 'Save' })).toBeInTheDocument()
})

test('editing keeps what was typed, and still says so when somebody else changed the record meanwhile', async () => {
  let stored = an()
  const fetchMock = open('#/sample.order/1/edit', { [RECORD]: () => ok(stored), 'PATCH /api/docs/sample.order/1': rejected('conflict') })
  const title = await screen.findByRole('textbox', { name: 'Título' })
  await userEvent.clear(title)
  await userEvent.type(title, 'My version')

  stored = an({ version: 2, outcome: 'Of somebody else' })
  await toEnglish()

  expect(await screen.findByRole('textbox', { name: 'Title' })).toHaveValue('My version')
  await userEvent.click(screen.getByRole('button', { name: 'Save' }))
  // With the version that was read when the form opened, and only what the person changed.
  await waitFor(() => expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toEqual([{ title: 'My version', version: 1 }]))
  expect(await screen.findByRole('alert')).toHaveTextContent('Someone else changed this record')
})

test('the detail keeps what an action was asking for, and says it in the new language', async () => {
  open('#/sample.order/1', { [RECORD]: ok(an()) })
  await userEvent.click(await screen.findByRole('button', { name: 'Terminar' }))
  await userEvent.type(screen.getByRole('textbox', { name: 'Resultado' }), 'Two coats')

  await toEnglish()

  expect(await screen.findByRole('textbox', { name: 'Outcome' })).toHaveValue('Two coats')
  expect(screen.getByRole('button', { name: 'Finish' })).toBeInTheDocument()
  expect(screen.getByText('Draft')).toBeInTheDocument()
})

test('an action half done goes with the version it was opened on, so what somebody else saved meanwhile is not written over', async () => {
  let stored = an()
  const fetchMock = open('#/sample.order/1', { [RECORD]: () => ok(stored), 'PATCH /api/docs/sample.order/1': rejected('conflict') })
  await userEvent.click(await screen.findByRole('button', { name: 'Terminar' }))
  await userEvent.type(screen.getByRole('textbox', { name: 'Resultado' }), 'Mine')

  stored = an({ version: 2, outcome: 'Of somebody else' })
  await toEnglish()
  expect(await screen.findByText('Of somebody else')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Finish' }))

  await waitFor(() => expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toEqual([{ status: 'done', outcome: 'Mine', version: 1 }]))
  expect(await screen.findByRole('alert')).toHaveTextContent('Someone else changed this record')
})

test('what was asked for before saving and arrives after it is asked for again, and does not undo what is in sight', async () => {
  let stored: Role = { ...technician(), id: 'r-desk', name: 'Desk', origin: null }
  const late: (() => void)[] = []
  let isSlow = false
  const fetchMock = open('#/roles/r-desk', {
    // What is read when it is asked for, however long it takes to arrive.
    'GET /api/roles': () => {
      const read = ok([stored])
      if (!isSlow) return read
      isSlow = false
      return new Promise((resolve) => late.push(() => resolve(read)))
    },
    'GET /api/permissions': () => ok(catalog()),
    'PATCH /api/roles/r-desk': () => ok((stored = { ...stored, name: 'Help desk' })),
  })
  const name = await screen.findByRole('textbox', { name: 'Nombre' })
  await userEvent.clear(name)
  await userEvent.type(name, 'Help desk')
  isSlow = true
  await toEnglish()
  await userEvent.click(screen.getByRole('button', { name: 'Save' }))
  expect(await screen.findByRole('heading', { name: 'Help desk' })).toBeInTheDocument()

  const asked = () => fetchMock.mock.calls.filter(([url, init]) => url === '/api/roles' && !init?.method).length
  const before = asked()
  late[0]!()

  await waitFor(() => expect(asked()).toBe(before + 1))
  expect(await screen.findByRole('checkbox', { name: /Order: Create/ })).toBeInTheDocument()
  expect(screen.getByRole('heading', { name: 'Help desk' })).toBeInTheDocument()
  expect(screen.getByRole('textbox', { name: 'Name' })).toHaveValue('Help desk')
})

test.each([1, 2, 6, 12])('what was read before saving does not win over what was saved when both answers arrive together, %i steps apart', async (steps) => {
  const stored: Role = { ...technician(), id: 'r-desk', name: 'Desk', origin: null }
  const answers: Record<string, () => void> = {}
  const held = (name: string, body: unknown) => new Promise((resolve) => (answers[name] = () => resolve(body)))
  let isSlow = false
  open('#/roles/r-desk', {
    'GET /api/roles': () => (isSlow ? held('read', ok([{ ...stored }])) : ok([{ ...stored }])),
    'GET /api/permissions': () => ok(catalog()),
    'PATCH /api/roles/r-desk': () => held('saved', ok({ ...stored, name: 'Help desk' })),
  })
  const name = await screen.findByRole('textbox', { name: 'Nombre' })
  await userEvent.clear(name)
  await userEvent.type(name, 'Help desk')
  isSlow = true
  await toEnglish()
  await userEvent.click(screen.getByRole('button', { name: 'Save' }))

  answers.read!()
  for (let step = 0; step < steps; step++) await Promise.resolve()
  answers.saved!()

  expect(await screen.findByRole('heading', { name: 'Help desk' })).toBeInTheDocument()
  expect(await screen.findByText('Done.')).toBeInTheDocument()
  expect(screen.getByRole('textbox', { name: 'Name' })).toHaveValue('Help desk')
})

test('a comment half written stays when the language changes', async () => {
  open('#/sample.order/1', { [RECORD]: ok(an()) })
  await userEvent.type(await screen.findByRole('textbox', { name: 'Comentario' }), 'On my way')

  await toEnglish()

  expect(await screen.findByRole('textbox', { name: 'Comment' })).toHaveValue('On my way')
})

const catalog = (): PermissionCatalog => ({
  core: ['core.users', 'core.roles', 'core.access_settings', 'core.change_log', 'core.change_log_export'],
  packages: [{
    name: 'sample', label: said('Módulo de muestra', 'Sample module'),
    documents: [{ key: 'sample.order', label: said('Orden', 'Order'), read: 'sample.order.read', create: 'sample.order.create', update: 'sample.order.update', history: 'sample.order.history' }],
  }],
})
const technician = (): Role => ({ id: 'r-tech', name: said('Técnico', 'Technician'), isActive: true, isSystem: false, origin: 'sample.technician', permissions: [] })

test('a new role keeps its name and what was marked when the language changes', async () => {
  open('#/roles/new', { 'GET /api/roles': () => ok([technician()]), 'GET /api/permissions': () => ok(catalog()) })
  await userEvent.type(await screen.findByRole('textbox', { name: 'Nombre' }), 'Front desk')
  await userEvent.click(screen.getByRole('checkbox', { name: /Orden: Dar de alta/ }))

  await toEnglish()

  expect(await screen.findByRole('textbox', { name: 'Name' })).toHaveValue('Front desk')
  expect(await screen.findByRole('checkbox', { name: /Order: Create/ })).toBeChecked()
})

test('a factory role shows its name in the new language, unless the person was typing another', async () => {
  open('#/roles/r-tech', { 'GET /api/roles': () => ok([technician()]), 'GET /api/permissions': () => ok(catalog()) })
  expect(await screen.findByRole('textbox', { name: 'Nombre' })).toHaveValue('Técnico')

  await toEnglish()

  expect(await screen.findByRole('heading', { name: 'Technician' })).toBeInTheDocument()
  const name = screen.getByRole('textbox', { name: 'Name' })
  expect(name).toHaveValue('Technician')

  await userEvent.clear(name)
  await userEvent.type(name, 'Help desk')
  await userEvent.click(screen.getByRole('button', { name: /Ana Admin/ }))
  await userEvent.click(screen.getByRole('button', { name: 'Español' }))
  expect(await screen.findByRole('heading', { name: 'Técnico' })).toBeInTheDocument()
  expect(screen.getByRole('textbox', { name: 'Nombre' })).toHaveValue('Help desk')
})

const person = (): UserAccount => ({
  id: 'u1', username: 'rsoto', name: 'Rosa Soto', isActive: true, mustChangePassword: false, isLocked: false, isSystem: false,
  roles: [{ id: 'r-tech', name: said('Técnico', 'Technician') }],
})

test('a new account keeps what was typed and the step it was in when the language changes', async () => {
  open('#/users/new', { 'GET /api/users/roles': () => ok([{ id: 'r-tech', name: said('Técnico', 'Technician') }]) })
  await userEvent.type(await screen.findByRole('textbox', { name: 'Nombre' }), 'Rosa')
  await userEvent.type(screen.getByRole('textbox', { name: 'Apellido paterno' }), 'Soto')
  await userEvent.type(screen.getByRole('textbox', { name: 'Usuario' }), 'rsoto')
  await userEvent.click(screen.getByRole('button', { name: 'Siguiente' }))
  await userEvent.click(await screen.findByRole('checkbox', { name: 'Técnico' }))

  await toEnglish()

  expect(await screen.findByRole('checkbox', { name: 'Technician' })).toBeChecked()
  await userEvent.click(screen.getByRole('button', { name: 'Previous' }))
  expect(screen.getByRole('textbox', { name: 'First name' })).toHaveValue('Rosa')
})

test('the list of accounts names the roles in the new language', async () => {
  open('#/users', { 'GET /api/users': () => ok([person()]) })
  expect(await screen.findByRole('cell', { name: 'Técnico' })).toBeInTheDocument()

  await toEnglish()

  expect(await screen.findByRole('cell', { name: 'Technician' })).toBeInTheDocument()
})

test('the screen of an account keeps the roles marked and not saved', async () => {
  open('#/users/u1', {
    'GET /api/users': () => ok([person()]),
    'GET /api/users/roles': () => ok([{ id: 'r-tech', name: said('Técnico', 'Technician') }, { id: 'r-desk', name: 'Desk' }]),
  })
  await userEvent.click(await screen.findByRole('checkbox', { name: 'Desk' }))

  await toEnglish()

  expect(await screen.findByRole('checkbox', { name: 'Technician' })).toBeChecked()
  expect(screen.getByRole('checkbox', { name: 'Desk' })).toBeChecked()
})

test('a role somebody else took away from an account is not given back by whoever had it open', async () => {
  const roles = () => [{ id: 'r-tech', name: said('Técnico', 'Technician') }, { id: 'r-desk', name: 'Desk' }, { id: 'r-boss', name: 'Boss' }]
  let held = roles().filter((role) => role.id !== 'r-desk')
  const fetchMock = open('#/users/u1', {
    'GET /api/users': () => ok([{ ...person(), roles: held }]),
    'GET /api/users/roles': () => ok(roles()),
    'PATCH /api/users/u1': () => ok(person()),
  })
  await userEvent.click(await screen.findByRole('checkbox', { name: 'Desk' }))

  held = [person().roles[0]!]
  await toEnglish()

  expect(await screen.findByRole('checkbox', { name: 'Technician' })).toBeChecked()
  expect(screen.getByRole('checkbox', { name: 'Boss' })).not.toBeChecked()
  await userEvent.click(screen.getByRole('button', { name: 'Save roles' }))
  await waitFor(() => expect(sent(fetchMock, 'PATCH', '/api/users/u1')).toEqual([{ roles: ['r-tech', 'r-desk'] }]))
})

test('a permission somebody else took away from a role is not given back, and what the person marked stays', async () => {
  let given = grants('sample.order.read', 'sample.order.create')
  const fetchMock = open('#/roles/r-tech', {
    'GET /api/roles': () => ok([{ ...technician(), permissions: given }]),
    'GET /api/permissions': () => ok(catalog()),
    'PATCH /api/roles/r-tech': () => ok(technician()),
  })
  await userEvent.click(await screen.findByRole('checkbox', { name: /Orden: Modificar/ }))

  given = grants('sample.order.read')
  await toEnglish()

  expect(await screen.findByRole('checkbox', { name: /Order: Create/ })).not.toBeChecked()
  await userEvent.click(screen.getByRole('button', { name: 'Save' }))
  await waitFor(() =>
    expect(sent(fetchMock, 'PATCH', '/api/roles/r-tech')).toEqual([{ name: 'Technician', permissions: grants('sample.order.read', 'sample.order.update') }]))
})

test('the values of a catalog are named in the new language', async () => {
  const kinds = (): DocumentDescription => ({
    key: 'sample.order', label: said('Tipo', 'Kind'), package: 'sample', canUpdate: true, catalog: { nameMaxLength: 100, toneField: null },
    fields: [field('name', said('Nombre', 'Name'), 'text', { required: true })],
  })
  open('#/sample.order', {
    'GET /api/meta/sample.order': () => ok(kinds()),
    'GET /api/docs/sample.order': () => ok([{ id: '1', version: 1, name: said('Baja', 'Low'), position: 1, is_active: true, is_default: false }]),
  })
  expect(await screen.findByRole('cell', { name: 'Baja' })).toBeInTheDocument()

  await toEnglish()

  expect(await screen.findByRole('cell', { name: 'Low' })).toBeInTheDocument()
})

test('editing a value of a catalog, its name follows the language and is not sent as if it had been changed', async () => {
  const fetchMock = open('#/sample.order/1/edit', {
    'GET /api/meta/sample.order': () =>
      ok(kinds({ fields: [field('name', said('Nombre', 'Name'), 'text', { required: true }), field('notes', said('Notas', 'Notes'), 'text')] })),
    [RECORD]: () => ok({ ...low(), notes: null }),
    'PATCH /api/docs/sample.order/1': () => ok(low()),
  })
  await userEvent.type(await screen.findByRole('textbox', { name: 'Notas' }), 'When there is time')
  expect(screen.getByRole('textbox', { name: 'Nombre' })).toHaveValue('Baja')

  await toEnglish()

  expect(await screen.findByRole('textbox', { name: 'Name' })).toHaveValue('Low')
  expect(screen.getByRole('textbox', { name: 'Notes' })).toHaveValue('When there is time')
  await userEvent.click(screen.getByRole('button', { name: 'Save' }))
  await waitFor(() => expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toEqual([{ notes: 'When there is time', version: 1 }]))
})

test('without an answer in the new language what was there stays, with what was typed', async () => {
  let isDown = false
  open('#/sample.order/new', {
    'GET /api/meta/sample.order': () => {
      if (isDown) throw new TypeError('Failed to fetch')
      return ok(order())
    },
  })
  await userEvent.type(await screen.findByRole('textbox', { name: 'Título' }), 'Broken printer')

  isDown = true
  await toEnglish()

  expect(await screen.findByRole('button', { name: 'Save' })).toBeInTheDocument()
  expect(within(screen.getByRole('main')).getByRole('textbox', { name: 'Título' })).toHaveValue('Broken printer')
})

// ---- What the screen had already said ----

const kinds = (over: Partial<DocumentDescription> = {}): DocumentDescription => ({
  key: 'sample.order', label: said('Tipo', 'Kind'), package: 'sample', canUpdate: true, catalog: { nameMaxLength: 100, toneField: null },
  fields: [field('name', said('Nombre', 'Name'), 'text', { required: true })], ...over,
})
const low = (): DocumentRecord => ({ id: '1', version: 1, name: said('Baja', 'Low'), position: 1, is_active: true, is_default: false })
const high = (): DocumentRecord => ({ id: '2', version: 1, name: said('Alta', 'High'), position: 2, is_active: true, is_default: false })

test('the entrance words again, in the new language, what it had said of a sign-in', async () => {
  serve({ 'GET /api/session': ok({ state: 'signed_out', company: { name: 'Acme' } }), 'POST /api/session': rejected('invalid_credentials') })
  render(<App />)
  await userEvent.click(await screen.findByRole('button', { name: 'Entrar' }))
  expect(await screen.findByRole('alert')).toHaveTextContent('Hay datos por corregir.')
  await userEvent.click(screen.getByRole('button', { name: 'English' }))
  expect(screen.getByRole('alert')).toHaveTextContent('There are fields to fix.')

  await userEvent.type(screen.getByLabelText('Username'), 'ana')
  await userEvent.type(screen.getByLabelText('Password'), 'x')
  await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))
  expect(await screen.findByText('Incorrect username or password.')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Español' }))
  expect(screen.getByRole('alert')).toHaveTextContent('El usuario o la contraseña no son correctos.')
})

test('a form that was not saved says it in the new language', async () => {
  open('#/sample.order/new', { 'POST /api/docs/sample.order': rejected('internal') })
  await userEvent.type(await screen.findByRole('textbox', { name: 'Título' }), 'Broken printer')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))
  expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo guardar.')

  await toEnglish()

  expect(screen.getByRole('alert')).toHaveTextContent('Could not save. Please try again.')
})

test('what was done to an account, and why it was refused, are said in the new language', async () => {
  let answer: unknown = ok(person())
  open('#/users', { 'GET /api/users': () => ok([{ ...person(), isLocked: true }]), 'PATCH /api/users/u1': () => answer })
  const unlock = async (more: RegExp, name: string) => {
    await userEvent.click(await screen.findByRole('button', { name: more }))
    await userEvent.click(screen.getByRole('button', { name }))
  }
  await unlock(/Más acciones/, 'Desbloquear')
  expect(await screen.findByText('Hecho.')).toBeInTheDocument()
  await toEnglish()
  expect(screen.getByText('Done.')).toBeInTheDocument()

  answer = rejected('own_account')
  await screen.findByRole('cell', { name: 'Technician' })
  await unlock(/More actions/, 'Unlock')
  expect(await screen.findByRole('alert')).toHaveTextContent('This is your own account')
  await userEvent.click(screen.getByRole('button', { name: /Ana Admin/ }))
  await userEvent.click(screen.getByRole('button', { name: 'Español' }))
  expect(screen.getByRole('alert')).toHaveTextContent('Es tu propia cuenta')
})

test('the detail words again why a change was refused, with the label of the field', async () => {
  open('#/sample.order/1', {
    [RECORD]: () => ok(an({ outcome: 'Two coats' })),
    'PATCH /api/docs/sample.order/1': rejected('validation', [{ field: 'status', code: 'invalid_transition', options: ['done'] }]),
  })
  await userEvent.click(await screen.findByRole('button', { name: 'Terminar' }))
  expect(await screen.findByRole('alert')).toHaveTextContent('Hecha')

  await toEnglish()

  await screen.findByRole('button', { name: 'Finish' })
  expect(screen.getByRole('alert')).toHaveTextContent('Status: From its current status it can only move to: Done.')
})

test('the detail words again what was just done, for whoever hears it', async () => {
  let stored = an({ outcome: 'Two coats' })
  open('#/sample.order/1', { [RECORD]: () => ok(stored), 'PATCH /api/docs/sample.order/1': () => ok((stored = { ...stored, status: 'done', version: 2 })) })
  await userEvent.click(await screen.findByRole('button', { name: 'Terminar' }))
  expect(await screen.findByText('Estado: Hecha')).toBeInTheDocument()

  await toEnglish()

  expect(await screen.findByText('Status: Done')).toBeInTheDocument()
})

test('a comment that was not taken, and a file that did not go up, say why in the new language', async () => {
  open('#/sample.order/1', {
    [RECORD]: ok(an()),
    'GET /api/meta/sample.order': () => ok({ ...order(), attachments: true }),
    'POST /api/docs/sample.order/1/attachments': rejected('validation', [{ field: 'file', code: 'file_empty' }]),
  })
  await userEvent.click(await screen.findByRole('button', { name: 'Comentar' }))
  expect(await screen.findByText('Escribe un comentario o adjunta un archivo.')).toBeInTheDocument()
  await userEvent.upload(within(screen.getByRole('region', { name: 'Adjuntos' })).getByLabelText('Adjuntar'), new File([], 'empty.txt'))
  expect(await screen.findByText('El archivo está vacío.')).toBeInTheDocument()

  await toEnglish()

  expect(screen.getByText('Write a comment or attach a file.')).toBeInTheDocument()
  expect(screen.getByText('The file is empty.')).toBeInTheDocument()
})

test('a catalog words again a move, naming the value as it is called now, and why an action was refused', async () => {
  let values = () => [low(), high()]
  open('#/sample.order', {
    'GET /api/meta/sample.order': () => ok(kinds()),
    'GET /api/docs/sample.order': () => ok(values()),
    'POST /api/docs/sample.order/2/move': () => {
      values = () => [{ ...high(), position: 1 }, { ...low(), position: 2 }]
      return ok({ ...high(), position: 1 })
    },
  })
  await userEvent.click(await screen.findByRole('button', { name: 'Subir Alta' }))
  expect(await screen.findByText('Alta subió al lugar 1.')).toBeInTheDocument()

  await toEnglish()

  expect(await screen.findByText('High moved to position 1.')).toBeInTheDocument()
})

test('a value says in the new language why it was not turned off, or that it was', async () => {
  let answer: unknown = rejected('is_default')
  let stored = low
  open('#/sample.order/1', {
    'GET /api/meta/sample.order': () => ok(kinds({ comments: false })),
    [RECORD]: () => ok(stored()),
    'POST /api/docs/sample.order/1/deactivate': () => answer,
  })
  await userEvent.click(await screen.findByRole('button', { name: 'Desactivar' }))
  expect(await screen.findByRole('alert')).toHaveTextContent('marca antes otro valor')
  await toEnglish()
  expect(screen.getByRole('alert')).toHaveTextContent('To deactivate it, first mark another value as default.')

  stored = () => ({ ...low(), version: 2, is_active: false })
  answer = ok(stored())
  await userEvent.click(await screen.findByRole('button', { name: 'Deactivate' }))
  expect(await screen.findByText('Low was deactivated.')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: /Ana Admin/ }))
  await userEvent.click(screen.getByRole('button', { name: 'Español' }))
  expect(await screen.findByText('Baja se desactivó.')).toBeInTheDocument()
})

test('a page keeps its language although another tab changes it or nothing can be remembered', async () => {
  const fetchMock = open('#/sample.order/new', { 'GET /api/docs/sample.order': ok([]) })
  await screen.findByRole('textbox', { name: 'Título' })
  await toEnglish()
  await screen.findByRole('textbox', { name: 'Title' })

  // Another tab went back to Spanish: this one goes on in English, also in what it asks for.
  window.localStorage.setItem('osme.language', 'es')
  fireEvent(window, new StorageEvent('storage', { key: 'osme.language', oldValue: 'en', newValue: 'es', storageArea: window.localStorage }))
  expect(screen.getByRole('textbox', { name: 'Title' })).toBeInTheDocument()
  fetchMock.mockClear()
  window.location.hash = '#/sample.order'
  expect(await screen.findByRole('link', { name: 'Create the first one' })).toBeInTheDocument()
  expect(fetchMock.mock.calls.length).toBeGreaterThan(0)
  for (const [, init] of fetchMock.mock.calls) expect(new Headers(init?.headers).get('Accept-Language')).toBe('en')

  window.localStorage.removeItem('osme.language')
  expect(getLanguage()).toBe('en')
  expect(document.documentElement.lang).toBe('en')
})

test('the title of the page is set again with the language', async () => {
  document.title = ''
  open('#/sample.order/new', {})
  await screen.findByRole('textbox', { name: 'Título' })
  await toEnglish()
  expect(document.title).toBe('OSME')
})
