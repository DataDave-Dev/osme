// SPDX-License-Identifier: LGPL-3.0-or-later
import { render, screen, waitFor, within } from '@testing-library/react'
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
    'GET /api/docs/sample.order/1/attachments?waiting=true': ok([]),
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
