// SPDX-License-Identifier: LGPL-3.0-or-later
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import App from './App'
import type { DocumentDescription, DocumentRecord, FieldDescription } from './api'
import { account, grants, ok, rejected, request, sampleModule, serve } from './test-helpers'

// The detail of a record, its actions, its edit screen and its history (specs/pantallas-genericas;
// change 0-3-1, decisions 4 and 14). The interface has no code for this document: all of it is
// drawn from the description.

const field = (name: string, label: string, type: FieldDescription['type'], rest: Partial<FieldDescription> = {}): FieldDescription => ({
  name, label, type, required: false, readOnly: false, maxLength: null, options: null, default: null, inList: true, ...rest,
})

const order: DocumentDescription = {
  key: 'sample.order',
  label: 'Order',
  package: 'sample',
  canUpdate: true,
  canReadHistory: false,
  fields: [
    field('title', 'Title', 'text', { required: true }),
    field('outcome', 'Outcome', 'long_text', { inList: false, requiredIn: ['done'], inCreate: false }),
    field('owner_id', 'Owner', 'account', { inCreate: false }),
    field('status', 'Status', 'state', {
      required: true, readOnly: true, default: 'draft',
      options: [
        { value: 'draft', label: 'Draft', tone: 'info' }, { value: 'sent', label: 'Sent', tone: 'warning' },
        { value: 'done', label: 'Done', tone: 'success' }, { value: 'archived', label: 'Archived', tone: 'neutral' },
      ],
    }),
    field('created_at', 'Created', 'datetime', { readOnly: true }),
  ],
  states: [
    { value: 'draft', label: 'Draft', tone: 'info', isInitial: true, isFinal: false },
    { value: 'sent', label: 'Sent', tone: 'warning', isInitial: false, isFinal: false },
    { value: 'done', label: 'Done', tone: 'success', isInitial: false, isFinal: false },
    { value: 'archived', label: 'Archived', tone: 'neutral', isInitial: false, isFinal: true },
  ],
  transitions: [
    { from: 'draft', to: 'sent', label: 'Send' }, { from: 'sent', to: 'done', label: 'Finish' },
    { from: 'done', to: 'sent', label: 'Reopen' }, { from: 'done', to: 'archived', label: 'Archive' },
  ],
}

const an = (over: Partial<DocumentRecord> = {}): DocumentRecord => ({
  id: '1', version: 1, title: 'Paint the door', outcome: null, owner_id: null, status: 'draft', created_at: '2026-11-27T15:30:00Z', ...over,
})

const RECORD = 'GET /api/docs/sample.order/1'
const CHANGE = 'PATCH /api/docs/sample.order/1'
const HISTORY = 'GET /api/docs/sample.order/1/history'
const OWNERS = 'GET /api/docs/sample.order/fields/owner_id/accounts'

function open(hash: string, routes: Record<string, unknown>, description: DocumentDescription = order) {
  const fetchMock = serve({
    'GET /api/session': ok(account()),
    'GET /api/meta': ok([{ key: description.key, label: description.label, package: description.package }]),
    'GET /api/packages': ok([sampleModule]),
    [`GET /api/meta/${description.key}`]: ok(description),
    ...routes,
  })
  window.location.hash = hash
  render(<App />)
  return fetchMock
}

/** The bodies sent with a method to a url, in order. */
const sent = (fetchMock: ReturnType<typeof serve>, method: string, url: string) =>
  fetchMock.mock.calls.filter(([to, init]) => to === url && init?.method === method).map(([, init]) => JSON.parse(init!.body as string))

const asked = (fetchMock: ReturnType<typeof serve>, url: string) => fetchMock.mock.calls.filter(([to]) => to === url).length

// ---- Detail ----

test('whoever can change a record sees its data, its state as a tag and what can be done from that state', async () => {
  open('#/sample.order/1', { [RECORD]: ok(an()) })

  expect(await screen.findByText('Paint the door')).toBeInTheDocument()
  expect(screen.getByText('Draft').closest('.tag')).toHaveClass('info')
  expect(screen.getByRole('link', { name: 'Editar' })).toHaveAttribute('href', '#/sample.order/1/edit')
  expect(screen.getByRole('button', { name: 'Send' })).toBeInTheDocument()
  // Only the transitions declared from the state it is in.
  for (const other of ['Finish', 'Reopen', 'Archive']) expect(screen.queryByRole('button', { name: other })).not.toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Tomar' })).toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Asignar' })).toBeInTheDocument()
})

test('whoever can only see a record is offered nothing to do with it', async () => {
  open('#/sample.order/1', { [RECORD]: ok(an({ owner_id: { id: 'u2', name: 'Bea Tech' } })) }, { ...order, canUpdate: false })

  expect(await screen.findByText('Paint the door')).toBeInTheDocument()
  expect(screen.getByText('Bea Tech')).toBeInTheDocument()
  expect(screen.getByText('Draft')).toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'Editar' })).not.toBeInTheDocument()
  for (const action of ['Send', 'Tomar', 'Asignar']) expect(screen.queryByRole('button', { name: action })).not.toBeInTheDocument()
})

test('a record in a final state offers nothing either', async () => {
  open('#/sample.order/1', { [RECORD]: ok(an({ status: 'archived', outcome: 'Delivered' })) })

  // A state is always a tag, also one that means nothing in particular.
  expect((await screen.findByText('Archived')).closest('.tag')).toHaveClass('neutral')
  expect(screen.queryByRole('link', { name: 'Editar' })).not.toBeInTheDocument()
  expect(screen.queryAllByRole('button').map((button) => button.textContent)).not.toContain('Asignar')
  expect(screen.queryByRole('button', { name: 'Tomar' })).not.toBeInTheDocument()
})

test('a document without states nor account fields offers only to edit', async () => {
  const plain = { ...request, canUpdate: true, canReadHistory: false }
  open('#/sample.request/1', { 'GET /api/docs/sample.request/1': ok({ id: '1', version: 1, subject: 'Plain', notes: null, kind: 'one', created_at: '2026-11-27T15:30:00Z' }) }, plain)

  expect(await screen.findByRole('link', { name: 'Editar' })).toHaveAttribute('href', '#/sample.request/1/edit')
  expect(within(screen.getByRole('main')).queryAllByRole('button')).toHaveLength(0)
})

test('choosing a transition sends it with the version read and the detail shows the new state and its actions', async () => {
  const fetchMock = open('#/sample.order/1', { [RECORD]: ok(an()), [CHANGE]: ok(an({ status: 'sent', version: 2 })) })

  await userEvent.click(await screen.findByRole('button', { name: 'Send' }))

  expect(await screen.findByRole('button', { name: 'Finish' })).toBeInTheDocument()
  expect(screen.getByText('Sent').closest('.tag')).toHaveClass('warning')
  expect(screen.queryByRole('button', { name: 'Send' })).not.toBeInTheDocument()
  expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toEqual([{ status: 'sent', version: 1 }])
})

test('a transition to a state that requires an empty field asks for it before anything is sent', async () => {
  const fetchMock = open('#/sample.order/1', {
    [RECORD]: ok(an({ status: 'sent', version: 2 })),
    [CHANGE]: ok(an({ status: 'done', outcome: 'Delivered', version: 3 })),
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Finish' }))
  const outcome = await screen.findByRole('textbox', { name: 'Outcome' })
  expect(outcome).toBeRequired()
  expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toEqual([])

  // Empty, it does not move: the field is marked and nothing travels.
  await userEvent.click(screen.getByRole('button', { name: 'Finish' }))
  expect(outcome).toHaveAccessibleDescription('Este dato es obligatorio.')
  expect(outcome).toHaveFocus()
  expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toEqual([])
  expect(screen.getByText('Sent')).toBeInTheDocument()

  await userEvent.type(outcome, 'Delivered')
  await userEvent.click(screen.getByRole('button', { name: 'Finish' }))

  expect(await screen.findByText('Done')).toBeInTheDocument()
  expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toEqual([{ status: 'done', outcome: 'Delivered', version: 2 }])
  expect(screen.queryByRole('textbox', { name: 'Outcome' })).not.toBeInTheDocument()
})

test('a transition whose required field is already filled goes straight', async () => {
  const fetchMock = open('#/sample.order/1', {
    [RECORD]: ok(an({ status: 'sent', outcome: 'Known', version: 2 })),
    [CHANGE]: ok(an({ status: 'done', outcome: 'Known', version: 3 })),
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Finish' }))

  expect(await screen.findByRole('button', { name: 'Archive' })).toBeInTheDocument()
  expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toEqual([{ status: 'done', version: 2 }])
})

test('taking a record assigns it to oneself with one action, which is not offered again', async () => {
  const fetchMock = open('#/sample.order/1', {
    [RECORD]: ok(an()),
    [CHANGE]: ok(an({ owner_id: { id: 'me', name: 'Ana Admin' }, version: 2 })),
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Tomar' }))

  expect(await within(screen.getByRole('main')).findByText('Ana Admin')).toBeInTheDocument()
  expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toEqual([{ owner_id: 'me', version: 1 }])
  expect(screen.queryByRole('button', { name: 'Tomar' })).not.toBeInTheDocument()
  // Taking it does not move its state.
  expect(screen.getByText('Draft')).toBeInTheDocument()
})

test('assigning offers the accounts the field accepts and leaving it unassigned', async () => {
  const fetchMock = open('#/sample.order/1', {
    [RECORD]: ok(an({ owner_id: { id: 'me', name: 'Ana Admin' } })),
    [OWNERS]: ok([{ id: 'me', name: 'Ana Admin' }, { id: 'u2', name: 'Bea Tech' }, { id: 'sys', name: null }]),
    [CHANGE]: () => ok(an({ owner_id: sent(fetchMock, 'PATCH', '/api/docs/sample.order/1').at(-1).owner_id ? { id: 'u2', name: 'Bea Tech' } : null, version: 2 })),
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Asignar' }))
  const choice = await screen.findByRole('combobox', { name: 'Owner' })
  expect(within(choice).getAllByRole('option').map((option) => option.textContent)).toEqual(['Sin asignar', 'Ana Admin', 'Bea Tech', 'Cuenta de sistema'])
  expect(choice).toHaveValue('me')

  await userEvent.selectOptions(choice, 'Bea Tech')
  await userEvent.click(screen.getByRole('button', { name: 'Asignar' }))
  expect(await within(screen.getByRole('main')).findByText('Bea Tech')).toBeInTheDocument()
  expect(screen.queryByRole('combobox', { name: 'Owner' })).not.toBeInTheDocument()

  await userEvent.click(screen.getByRole('button', { name: 'Asignar' }))
  await userEvent.selectOptions(await screen.findByRole('combobox', { name: 'Owner' }), 'Sin asignar')
  await userEvent.click(screen.getByRole('button', { name: 'Asignar' }))

  await waitFor(() => expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toEqual([{ owner_id: 'u2', version: 1 }, { owner_id: null, version: 2 }]))
})

test('an action over a record somebody else changed says so, changes nothing and offers to reload', async () => {
  let stored = an()
  open('#/sample.order/1', { [RECORD]: () => ok(stored), [CHANGE]: rejected('conflict') })

  await userEvent.click(await screen.findByRole('button', { name: 'Send' }))

  const notice = await screen.findByRole('alert')
  expect(notice).toHaveTextContent('Otra persona cambió este registro')
  expect(screen.getByText('Draft')).toBeInTheDocument()

  stored = an({ title: 'Paint the gate', status: 'sent', version: 2 })
  await userEvent.click(within(notice).getByRole('button', { name: 'Recargar' }))

  expect(await screen.findByText('Paint the gate')).toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Finish' })).toBeInTheDocument()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
})

// ---- History ----

const movements = [
  { id: 'h2', occurredAt: '2026-11-28T10:00:00Z', action: 'update', by: 'Bea Tech', changes: [{ field: 'status', label: 'Status', old: 'Draft', new: 'Sent' }] },
  { id: 'h1', occurredAt: '2026-11-27T15:30:00Z', action: 'create', by: null, changes: [{ field: 'title', label: 'Title', old: null, new: 'Paint the door' }] },
]

test('with the permission the history is a timeline, newest first, with who, when and what changed', async () => {
  open('#/sample.order/1', { [RECORD]: ok(an({ status: 'sent', version: 2 })), [HISTORY]: ok(movements) }, { ...order, canReadHistory: true })

  const timeline = await screen.findByRole('region', { name: 'Historial' })
  const items = await within(timeline).findAllByRole('listitem')
  const [changed, created] = items.filter((item) => item.parentElement?.classList.contains('activity'))

  expect(changed).toHaveTextContent('Bea Tech')
  expect(changed).toHaveTextContent('Status: Draft → Sent')
  expect(within(changed).getByText('Edición')).toBeInTheDocument()
  // The system account has no name of a person: the interface names it.
  expect(created).toHaveTextContent('Cuenta de sistema')
  expect(created).toHaveTextContent('Title: Paint the door')
  expect(within(created).getByText('Alta')).toBeInTheDocument()
  expect(timeline.querySelectorAll('time')).toHaveLength(2)
  // The icons say nothing a reader does not already hear in words.
  for (const icon of timeline.querySelectorAll('svg')) expect(icon).toHaveAttribute('aria-hidden', 'true')
})

test('without the permission there is no timeline and the history is never asked for', async () => {
  const fetchMock = open('#/sample.order/1', { [RECORD]: ok(an()), [HISTORY]: ok(movements) })

  expect(await screen.findByText('Paint the door')).toBeInTheDocument()
  expect(screen.queryByRole('region', { name: 'Historial' })).not.toBeInTheDocument()
  expect(asked(fetchMock, '/api/docs/sample.order/1/history')).toBe(0)
})

test('the timeline shows the new movement after an action, without reloading the page', async () => {
  let history = [movements[1]]
  open('#/sample.order/1', {
    [RECORD]: ok(an()),
    [HISTORY]: () => ok(history),
    [CHANGE]: () => {
      history = movements
      return ok(an({ status: 'sent', version: 2 }))
    },
  }, { ...order, canReadHistory: true })
  expect(await screen.findByText('Title: Paint the door')).toBeInTheDocument()
  expect(screen.queryByText('Status: Draft → Sent')).not.toBeInTheDocument()

  await userEvent.click(screen.getByRole('button', { name: 'Send' }))

  expect(await screen.findByText('Status: Draft → Sent')).toBeInTheDocument()
})

// ---- Edit ----

test('the edit form opens with what is stored, without a control for the state nor for the account', async () => {
  open('#/sample.order/1/edit', { [RECORD]: ok(an({ outcome: 'So far', owner_id: { id: 'u2', name: 'Bea Tech' } })) })

  expect(await screen.findByRole('textbox', { name: 'Title' })).toHaveValue('Paint the door')
  expect(screen.getByRole('textbox', { name: 'Title' })).toBeRequired()
  expect(screen.getByRole('textbox', { name: 'Outcome' })).toHaveValue('So far')
  expect(screen.getByRole('textbox', { name: 'Outcome' })).not.toBeRequired()
  expect(screen.queryByLabelText('Status')).not.toBeInTheDocument()
  expect(screen.queryByLabelText('Owner')).not.toBeInTheDocument()
  expect(screen.getByRole('link', { name: 'Cancelar' })).toHaveAttribute('href', '#/sample.order/1')
})

test('saving sends only what changed with the version read and goes back to the detail', async () => {
  let stored = an()
  const fetchMock = open('#/sample.order/1/edit', {
    [RECORD]: () => ok(stored),
    [CHANGE]: () => {
      stored = an({ title: 'Paint the gate', version: 2 })
      return ok(stored)
    },
  })

  const title = await screen.findByRole('textbox', { name: 'Title' })
  await userEvent.clear(title)
  await userEvent.type(title, 'Paint the gate')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  await waitFor(() => expect(window.location.hash).toBe('#/sample.order/1'))
  expect(await screen.findByText('Paint the gate')).toBeInTheDocument()
  expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toEqual([{ title: 'Paint the gate', version: 1 }])
})

test('cancelling the edit goes back to the detail and sends nothing', async () => {
  const fetchMock = open('#/sample.order/1/edit', { [RECORD]: ok(an()) })

  const title = await screen.findByRole('textbox', { name: 'Title' })
  await userEvent.clear(title)
  await userEvent.type(title, 'Never saved')
  await userEvent.click(screen.getByRole('link', { name: 'Cancelar' }))

  await waitFor(() => expect(window.location.hash).toBe('#/sample.order/1'))
  expect(await screen.findByText('Paint the door')).toBeInTheDocument()
  expect(screen.queryByText('Never saved')).not.toBeInTheDocument()
  expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toEqual([])
})

test('the edit form holds back a required field left empty and one the current state requires', async () => {
  const fetchMock = open('#/sample.order/1/edit', { [RECORD]: ok(an({ status: 'done', outcome: 'Delivered', version: 3 })) })

  const outcome = await screen.findByRole('textbox', { name: 'Outcome' })
  // While the record is in the state that requires it, the field is marked as required.
  expect(outcome).toBeRequired()
  await userEvent.clear(outcome)
  await userEvent.clear(screen.getByRole('textbox', { name: 'Title' }))
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  expect(screen.getByRole('textbox', { name: 'Title' })).toHaveAccessibleDescription('Este dato es obligatorio.')
  expect(outcome).toHaveAccessibleDescription('Este dato es obligatorio.')
  expect(screen.getByRole('textbox', { name: 'Title' })).toHaveFocus()
  expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toEqual([])
})

test('what the server rejects is said next to its field and what was typed stays', async () => {
  open('#/sample.order/1/edit', { [RECORD]: ok(an()), [CHANGE]: rejected('validation', [{ field: 'title', code: 'too_long', maxLength: 5 }]) })

  const title = await screen.findByRole('textbox', { name: 'Title' })
  await userEvent.type(title, ' twice')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  await waitFor(() => expect(title).toHaveAccessibleDescription('Máximo 5 caracteres.'))
  expect(title).toHaveValue('Paint the door twice')
  expect(window.location.hash).toBe('#/sample.order/1/edit')
})

test('opening the edit screen without the permission says so and shows no form', async () => {
  open('#/sample.order/1/edit', { [RECORD]: ok(an()) }, { ...order, canUpdate: false })

  expect(await screen.findByRole('alert')).toHaveTextContent('Tu cuenta no tiene permiso para esto.')
  expect(screen.queryByRole('textbox')).not.toBeInTheDocument()
})

test('saving over a record somebody else changed says so, keeps what was typed and reloads on request', async () => {
  let stored = an()
  const fetchMock = open('#/sample.order/1/edit', { [RECORD]: () => ok(stored), [CHANGE]: rejected('conflict') })

  const title = await screen.findByRole('textbox', { name: 'Title' })
  await userEvent.clear(title)
  await userEvent.type(title, 'My version')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  const notice = await screen.findByRole('alert')
  expect(notice).toHaveTextContent('Otra persona cambió este registro')
  expect(screen.getByRole('textbox', { name: 'Title' })).toHaveValue('My version')
  expect(window.location.hash).toBe('#/sample.order/1/edit')
  // Nothing is saved nor thrown away until the person decides.
  expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toHaveLength(1)

  stored = an({ title: 'Their version', version: 2 })
  await userEvent.click(within(notice).getByRole('button', { name: 'Recargar' }))

  await waitFor(() => expect(screen.getByRole('textbox', { name: 'Title' })).toHaveValue('Their version'))
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
})

test('the list shows the state as a tag and the name of the account a field points at', async () => {
  open('#/sample.order', {
    'GET /api/docs/sample.order': ok([an({ status: 'sent', owner_id: { id: 'u2', name: 'Bea Tech' } }), an({ id: '2', title: 'Second' })]),
  })

  const rows = await screen.findAllByRole('row')
  expect(within(rows[0]).getAllByRole('columnheader').map((th) => th.textContent)).toEqual(['Title', 'Owner', 'Status', 'Created'])
  expect(within(rows[1]).getByText('Sent').closest('.tag')).toHaveClass('warning')
  expect(within(rows[1]).getByText('Bea Tech')).toBeInTheDocument()
  expect(within(rows[2]).getAllByRole('cell')[1]).toHaveTextContent('—')
})

// ---- What the reviews found (change 0-3-1, decision 16) ----

test('the form to create does not ask for what a record is not born with', async () => {
  const fetchMock = open('#/sample.order/new', {
    'GET /api/session': ok(account({ permissions: grants('sample.order.read', 'sample.order.create') })),
    'POST /api/docs/sample.order': ok(an()),
    'GET /api/docs/sample.order': ok([an()]),
  })

  await userEvent.type(await screen.findByRole('textbox', { name: 'Title' }), 'Paint the door')
  expect(screen.queryByRole('textbox', { name: 'Outcome' })).not.toBeInTheDocument()
  expect(screen.queryByLabelText('Owner')).not.toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  await waitFor(() => expect(sent(fetchMock, 'POST', '/api/docs/sample.order')).toEqual([{ title: 'Paint the door' }]))
})

test('what an action asks for takes the cursor, and cancelling gives it back to the title of the record', async () => {
  open('#/sample.order/1', { [RECORD]: ok(an({ status: 'sent', version: 2 })), [OWNERS]: ok([{ id: 'me', name: 'Ana Admin' }]) })

  await userEvent.click(await screen.findByRole('button', { name: 'Finish' }))
  expect(await screen.findByRole('textbox', { name: 'Outcome' })).toHaveFocus()
  await userEvent.click(screen.getByRole('button', { name: 'Cancelar' }))
  expect(screen.getByRole('heading', { level: 1, name: 'Order' })).toHaveFocus()

  await userEvent.click(screen.getByRole('button', { name: 'Asignar' }))
  expect(await screen.findByRole('combobox', { name: 'Owner' })).toHaveFocus()
  await userEvent.keyboard('{Tab}{Tab}{Enter}')
  expect(screen.queryByRole('combobox', { name: 'Owner' })).not.toBeInTheDocument()
  expect(screen.getByRole('heading', { level: 1, name: 'Order' })).toHaveFocus()
})

test('a change that went through is said to a screen reader and leaves the cursor on the title of the record', async () => {
  open('#/sample.order/1', { [RECORD]: ok(an()), [CHANGE]: ok(an({ status: 'sent', version: 2 })) })
  expect(await screen.findByRole('button', { name: 'Send' })).toBeInTheDocument()
  expect(screen.getByRole('status')).toBeEmptyDOMElement()

  await userEvent.click(screen.getByRole('button', { name: 'Send' }))

  await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent('Status: Sent'))
  expect(screen.getByRole('heading', { level: 1, name: 'Order' })).toHaveFocus()
})

test('a transition the server rejects says why, not only that it could not be saved', async () => {
  open('#/sample.order/1', {
    [RECORD]: ok(an()),
    [CHANGE]: rejected('validation', [{ field: 'status', code: 'invalid_transition', options: ['done'] }]),
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Send' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('Status: Desde su estado solo se puede pasar a: Done.')
  expect(screen.getByText('Draft')).toBeInTheDocument()
})

test('a state with no way out says so instead of an empty list', async () => {
  open('#/sample.order/1', { [RECORD]: ok(an()), [CHANGE]: rejected('validation', [{ field: 'status', code: 'invalid_transition', options: [] }]) })

  await userEvent.click(await screen.findByRole('button', { name: 'Send' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('Status: Desde su estado no se puede pasar a ningún otro.')
})

test('assigning shows and sends the same thing when whoever had the record is no longer one of the accounts', async () => {
  const fetchMock = open('#/sample.order/1', {
    [RECORD]: ok(an({ owner_id: { id: 'gone', name: 'Left Long Ago' } })),
    [OWNERS]: ok([{ id: 'me', name: 'Ana Admin' }]),
    [CHANGE]: ok(an({ owner_id: null, version: 2 })),
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Asignar' }))
  expect(await screen.findByRole('combobox', { name: 'Owner' })).toHaveValue('')
  await userEvent.click(screen.getByRole('button', { name: 'Asignar' }))

  await waitFor(() => expect(sent(fetchMock, 'PATCH', '/api/docs/sample.order/1')).toEqual([{ owner_id: null, version: 1 }]))
})

test('a history that reached its limit says where the rest is', async () => {
  const many = Array.from({ length: 200 }, (_, index) => ({ ...movements[0], id: `h${index}` }))
  open('#/sample.order/1', { [RECORD]: ok(an()), [HISTORY]: ok(many) }, { ...order, canReadHistory: true })

  expect(await screen.findByText('Se muestran los 200 movimientos más recientes. Los anteriores están en la Bitácora.')).toBeInTheDocument()
})

test('a short history says nothing of a limit', async () => {
  open('#/sample.order/1', { [RECORD]: ok(an()), [HISTORY]: ok(movements) }, { ...order, canReadHistory: true })

  expect(await screen.findByText('Title: Paint the door')).toBeInTheDocument()
  expect(screen.queryByText(/movimientos más recientes/)).not.toBeInTheDocument()
})

// ---- The conversation in the timeline (change 0-3-3, decisions 4, 20 and 25) ----

const COMMENTS = 'GET /api/docs/sample.order/1/comments'
const talked: DocumentDescription = { ...order, comments: true, canReadHistory: true }
const said = (over: Record<string, unknown> = {}) => ({
  id: 'c1', createdAt: '2026-11-27T18:00:00Z', by: 'Cleo Client', body: 'It still fails', isInternal: false, attachments: [], ...over,
})
const talk = (items: unknown[], hasMore = false) => ok({ items, hasMore })
const lines = (timeline: HTMLElement) => [...timeline.querySelectorAll<HTMLElement>('.activity > li')]

test('comments and history go in one timeline by date, and the box of a comment stands for its movement', async () => {
  const logged = [
    movements[0],
    { id: 'h4', occurredAt: '2026-11-27T19:00:00Z', action: 'detach', by: 'Cleo Client', changes: [{ field: 'attachment', label: 'Adjunto', old: 'door.png (47 KB)', new: null }] },
    { id: 'h3', occurredAt: '2026-11-27T18:00:00Z', action: 'comment', by: 'Cleo Client', changes: [{ field: 'comment', label: 'Comentario', old: null, new: 'Público' }] },
    { id: 'h5', occurredAt: '2026-11-27T17:00:00Z', action: 'attach', by: 'Cleo Client', changes: [{ field: 'attachment', label: 'Adjunto', old: null, new: 'door.png (47 KB)' }] },
    movements[1],
  ]
  open('#/sample.order/1', { [RECORD]: ok(an({ status: 'sent', version: 2 })), [HISTORY]: ok(logged), [COMMENTS]: talk([said()]) }, talked)

  const timeline = await screen.findByRole('region', { name: 'Conversación' })
  await within(timeline).findByText('It still fails')
  const [changed, removed, comment, added, created] = lines(timeline)

  expect(lines(timeline)).toHaveLength(5)
  expect(changed).toHaveTextContent('Status: Draft → Sent')
  expect(within(removed!).getByText('Adjunto quitado')).toBeInTheDocument()
  expect(removed).toHaveTextContent('Adjunto: door.png (47 KB)')
  expect(comment).toHaveTextContent('Cleo Client')
  expect(comment).toHaveTextContent('It still fails')
  expect(within(comment!).getByText('Comentario')).toBeInTheDocument()
  expect(comment!.querySelector('time')).toHaveAttribute('datetime', '2026-11-27T18:00:00Z')
  expect(within(added!).getByText('Adjunto')).toBeInTheDocument()
  expect(added).toHaveTextContent('Adjunto: door.png (47 KB)')
  expect(created).toHaveTextContent('Title: Paint the door')
  // The comment is said once: its movement of the change log is not drawn.
  expect(timeline).not.toHaveTextContent('Público')
  for (const icon of timeline.querySelectorAll('svg')) expect(icon).toHaveAttribute('aria-hidden', 'true')
})

test('without the permission to read the history the timeline holds only the comments, and the history is never asked for', async () => {
  const fetchMock = open(
    '#/sample.order/1',
    { [RECORD]: ok(an()), [HISTORY]: ok(movements), [COMMENTS]: talk([said()]) },
    { ...talked, canReadHistory: false },
  )

  const timeline = await screen.findByRole('region', { name: 'Conversación' })
  expect(await within(timeline).findByText('It still fails')).toBeInTheDocument()
  expect(lines(timeline)).toHaveLength(1)
  expect(timeline).not.toHaveTextContent('Alta')
  expect(asked(fetchMock, '/api/docs/sample.order/1/history')).toBe(0)
})

test('an internal note carries its tag in words, and its lock says nothing to a screen reader', async () => {
  open('#/sample.order/1', {
    [RECORD]: ok(an()), [HISTORY]: ok([]),
    [COMMENTS]: talk([said({ id: 'c2', body: 'Between us', isInternal: true, createdAt: '2026-11-27T19:00:00Z' }), said()]),
  }, talked)

  const timeline = await screen.findByRole('region', { name: 'Conversación' })
  await within(timeline).findByText('Between us')
  const [note, comment] = lines(timeline)

  const tag = within(note!).getByText('Nota interna').closest('.tag')
  expect(tag).toHaveClass('warning')
  expect(tag!.querySelector('svg')).toHaveAttribute('aria-hidden', 'true')
  expect(note).toHaveClass('internal')
  expect(comment).not.toHaveClass('internal')
  expect(within(comment!).queryByText('Nota interna')).not.toBeInTheDocument()
})

test('the text of a comment is shown as written: no markup is drawn and no address becomes a link', async () => {
  const body = '<b>bold</b> <img src=x onerror=alert(1)> https://example.com\nsecond line'
  open('#/sample.order/1', { [RECORD]: ok(an()), [HISTORY]: ok([]), [COMMENTS]: talk([said({ body })]) }, talked)

  const timeline = await screen.findByRole('region', { name: 'Conversación' })
  await waitFor(() => expect(timeline.querySelector('.comment-text')).not.toBeNull())
  const text = timeline.querySelector('.comment-text')!

  expect(text.textContent).toBe(body)
  expect(text.querySelector('b, img, a')).toBeNull()
})

test('a conversation that has more comments than the ones delivered says so, and a short one does not', async () => {
  open('#/sample.order/1', { [RECORD]: ok(an()), [HISTORY]: ok([]), [COMMENTS]: talk([said()], true) }, talked)
  expect(await screen.findByText('Se muestran los 200 comentarios más recientes.')).toBeInTheDocument()
})

test('a short conversation says nothing of a limit', async () => {
  open('#/sample.order/1', { [RECORD]: ok(an()), [HISTORY]: ok([]), [COMMENTS]: talk([said()]) }, talked)
  expect(await screen.findByText('It still fails')).toBeInTheDocument()
  expect(screen.queryByText(/comentarios más recientes/)).not.toBeInTheDocument()
})

test('a document that takes no comments shows no conversation nor a box to comment, and never asks for comments', async () => {
  const fetchMock = open('#/sample.order/1', { [RECORD]: ok(an()), [HISTORY]: ok(movements), [COMMENTS]: talk([said()]) }, { ...order, canReadHistory: true, canComment: true })

  expect(await screen.findByRole('region', { name: 'Historial' })).toBeInTheDocument()
  expect(await screen.findByText('Title: Paint the door')).toBeInTheDocument()
  expect(screen.queryByRole('region', { name: 'Conversación' })).not.toBeInTheDocument()
  expect(screen.queryByRole('textbox', { name: 'Comentario' })).not.toBeInTheDocument()
  expect(screen.queryByText('It still fails')).not.toBeInTheDocument()
  expect(asked(fetchMock, '/api/docs/sample.order/1/comments')).toBe(0)
})
