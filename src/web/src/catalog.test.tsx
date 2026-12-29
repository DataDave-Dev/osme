// SPDX-License-Identifier: LGPL-3.0-or-later
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import App from './App'
import type { DocumentDescription, DocumentRecord, FieldDescription } from './api'
import { account, grants, ok, rejected, sampleModule, serve } from './test-helpers'

// The screen of a catalog, the control of a field that points at one and how its value is shown
// (specs/pantallas-genericas; change 0-3-2, decisions 9, 14, 16.20, 16.24-26 and 19). The
// interface has no code for this catalog: all of it is drawn from what the server describes.

const field = (name: string, label: string, type: FieldDescription['type'], rest: Partial<FieldDescription> = {}): FieldDescription => ({
  name, label, type, required: false, readOnly: false, maxLength: null, options: null, default: null, inList: true, ...rest,
})

const tones = [
  { value: 'neutral', label: 'Neutral' }, { value: 'info', label: 'Information' }, { value: 'warning', label: 'Attention' },
  { value: 'danger', label: 'Urgent' },
]

const level: DocumentDescription = {
  key: 'sample.level',
  label: 'Level',
  pluralLabel: 'Levels',
  package: 'sample',
  isCatalog: true,
  catalog: { nameMaxLength: 20, toneField: 'tone' },
  canUpdate: true,
  canReadHistory: false,
  fields: [
    field('name', 'Name', 'text', { required: true, maxLength: 20 }),
    field('tone', 'Tone', 'option', { required: true, default: 'neutral', options: tones }),
    field('created_at', 'Created', 'datetime', { readOnly: true, inList: false }),
  ],
}

const value = (id: string, name: string, position: number, over: Partial<DocumentRecord> = {}): DocumentRecord => ({
  id, version: 1, name, tone: 'neutral', is_active: true, is_default: false, position, created_at: '2026-11-27T15:30:00Z', ...over,
})

const low = value('a', 'Low', 1, { tone: 'info' })
const medium = value('b', 'Medium', 2, { is_default: true })
const high = value('c', 'High', 3, { tone: 'danger' })
const old = value('d', 'Old', 4, { is_active: false, tone: 'warning' })

/** A document with a required field that points at the catalog, and one that may. */
const task: DocumentDescription = {
  key: 'sample.task',
  label: 'Task',
  package: 'sample',
  canUpdate: true,
  canReadHistory: false,
  fields: [
    field('title', 'Title', 'text', { required: true }),
    field('level_id', 'Level', 'reference', { required: true, reference: 'sample.level' }),
    field('created_at', 'Created', 'datetime', { readOnly: true }),
  ],
}

const pointer = (to: DocumentRecord) => ({ id: to.id, name: to.name as string, tone: to.tone as string })
const aTask = (to: DocumentRecord, over: Partial<DocumentRecord> = {}): DocumentRecord => ({
  id: '1', version: 1, title: 'Paint the door', level_id: pointer(to), created_at: '2026-11-27T15:30:00Z', ...over,
})
const offered = (...values: DocumentRecord[]) =>
  values.map((v) => ({ id: v.id, name: v.name, tone: v.tone, isDefault: v.is_default }))

const LEVELS = 'GET /api/docs/sample.level'
const VALUES = 'GET /api/docs/sample.task/fields/level_id/values'

function open(hash: string, routes: Record<string, unknown>, catalog: DocumentDescription = level) {
  const fetchMock = serve({
    'GET /api/session': ok(account({ permissions: grants('sample.level.read', 'sample.level.create', 'sample.task.read', 'sample.task.create') })),
    'GET /api/meta': ok([
      { key: task.key, label: task.label, package: task.package },
      { key: catalog.key, label: catalog.label, pluralLabel: catalog.pluralLabel, package: catalog.package, isCatalog: true },
    ]),
    'GET /api/packages': ok([sampleModule]),
    'GET /api/meta/sample.level': ok(catalog),
    'GET /api/meta/sample.task': ok(task),
    ...routes,
  })
  window.location.hash = hash
  render(<App />)
  return fetchMock
}

const sent = (fetchMock: ReturnType<typeof serve>, method: string, url: string) =>
  fetchMock.mock.calls.filter(([to, init]) => to === url && init?.method === method).map(([, init]) => JSON.parse(init!.body as string))

const said = () => screen.getAllByRole('status').map((region) => region.textContent).join(' ')

// ---- The list of a catalog ----

test('a catalog is delivered whole: with a hundred values its list does not say it shows the most recent ones', async () => {
  open('#/sample.level', { [LEVELS]: ok(Array.from({ length: 100 }, (_, i) => value(`v${i}`, `Level ${i}`, i + 1))) })

  expect(await screen.findAllByRole('row')).toHaveLength(101)
  expect(screen.queryByText(/más recientes/)).not.toBeInTheDocument()
})

test('the list of a catalog shows every value in the order received, the default and the deactivated one tagged, each with its tone', async () => {
  open('#/sample.level', { [LEVELS]: ok([low, medium, high, old]) })

  const rows = await screen.findAllByRole('row')

  expect(rows.slice(1).map((row) => within(row).getByRole('link').textContent)).toEqual(['Low', 'Medium', 'High', 'Old'])
  expect(within(rows[2]).getByText('Predeterminado')).toBeInTheDocument()
  expect(within(rows[4]).getByText('Inactivo')).toBeInTheDocument()
  expect(within(rows[1]).queryByText('Predeterminado')).not.toBeInTheDocument()
  expect(within(rows[1]).queryByText('Inactivo')).not.toBeInTheDocument()
  // The name carries the tone of its value; a neutral one is plain text.
  expect(within(rows[3]).getByRole('link').querySelector('.tag')).toHaveClass('danger')
  expect(within(rows[2]).getByRole('link').querySelector('.tag')).toBeNull()
  // What the engine keeps of a value is never shown raw.
  expect(screen.queryByText('true')).not.toBeInTheDocument()
})

test('the first value does not go up nor the last one down, and each button says which value it is of', async () => {
  open('#/sample.level', { [LEVELS]: ok([low, medium, high]) })

  await screen.findAllByRole('row')

  expect(screen.getByRole('columnheader', { name: 'Orden' })).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Subir Low' })).not.toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Bajar Low' })).toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Subir Medium' })).toHaveTextContent('Subir')
  expect(screen.getByRole('button', { name: 'Subir High' })).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Bajar High' })).not.toBeInTheDocument()
})

test('moving a value up sends the version read, shows the new order without leaving the list, keeps the cursor and says it', async () => {
  let moved = false
  const fetchMock = open('#/sample.level', {
    [LEVELS]: () => ok(moved ? [low, { ...high, position: 2, version: 2 }, { ...medium, position: 3, version: 2 }] : [low, medium, high]),
    'POST /api/docs/sample.level/c/move': () => {
      moved = true
      return ok({ ...high, position: 2, version: 2 })
    },
  })
  await screen.findAllByRole('row')

  await userEvent.click(screen.getByRole('button', { name: 'Subir High' }))

  await waitFor(() => expect(screen.getAllByRole('row').slice(1).map((row) => within(row).getByRole('link').textContent)).toEqual(['Low', 'High', 'Medium']))
  expect(sent(fetchMock, 'POST', '/api/docs/sample.level/c/move')).toEqual([{ version: 1, direction: 'up' }])
  expect(screen.getByRole('button', { name: 'Subir High' })).toHaveFocus()
  expect(said()).toContain('High subió al lugar 2.')
})

test('a value that reaches the top leaves the cursor on the button that is still there', async () => {
  let moved = false
  open('#/sample.level', {
    [LEVELS]: () => ok(moved ? [{ ...medium, position: 1, version: 2 }, { ...low, position: 2, version: 2 }, high] : [low, medium, high]),
    'POST /api/docs/sample.level/b/move': () => {
      moved = true
      return ok({ ...medium, position: 1, version: 2 })
    },
  })
  await screen.findAllByRole('row')

  await userEvent.click(screen.getByRole('button', { name: 'Subir Medium' }))

  await waitFor(() => expect(screen.getByRole('button', { name: 'Bajar Medium' })).toHaveFocus())
  expect(screen.queryByRole('button', { name: 'Subir Medium' })).not.toBeInTheDocument()
  expect(said()).toContain('Medium subió al lugar 1.')
})

test('a move over a value somebody else changed says so, offers to reload and moves nothing', async () => {
  open('#/sample.level', { [LEVELS]: ok([low, medium, high]), 'POST /api/docs/sample.level/c/move': rejected('conflict') })
  await screen.findAllByRole('row')

  await userEvent.click(screen.getByRole('button', { name: 'Subir High' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('Otra persona cambió este registro')
  expect(screen.getByRole('button', { name: 'Recargar' })).toBeInTheDocument()
  expect(screen.getAllByRole('row').slice(1).map((row) => within(row).getByRole('link').textContent)).toEqual(['Low', 'Medium', 'High'])
})

test('whoever only sees the catalog gets its values and nothing to do with them', async () => {
  const readOnly = { ...level, canUpdate: false }
  open('#/sample.level', { [LEVELS]: ok([low, medium, high]), 'GET /api/docs/sample.level/c': ok(high) }, readOnly)

  await screen.findAllByRole('row')

  expect(screen.queryByRole('columnheader', { name: 'Orden' })).not.toBeInTheDocument()
  expect(screen.queryByRole('button', { name: /Subir|Bajar/ })).not.toBeInTheDocument()

  await userEvent.click(screen.getByRole('link', { name: 'High' }))

  expect(await screen.findByRole('heading', { name: 'Level' })).toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'Editar' })).not.toBeInTheDocument()
  expect(screen.queryByRole('button', { name: /Desactivar|Reactivar|Marcar como predeterminado/ })).not.toBeInTheDocument()
})

// ---- The detail of a value ----

test('an active value that is not the default offers to deactivate it and to make it the default, never to delete it', async () => {
  open('#/sample.level/c', { 'GET /api/docs/sample.level/c': ok(high) })

  expect(await screen.findByRole('button', { name: 'Desactivar' })).toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Marcar como predeterminado' })).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Reactivar' })).not.toBeInTheDocument()
  expect(screen.queryByRole('button', { name: /Borrar|Eliminar/ })).not.toBeInTheDocument()
  expect(screen.queryByText('Inactivo')).not.toBeInTheDocument()
})

test('deactivating a value sends the version read, tags it as inactive, offers to reactivate it and says it', async () => {
  const fetchMock = open('#/sample.level/c', {
    'GET /api/docs/sample.level/c': ok(high),
    'POST /api/docs/sample.level/c/deactivate': ok({ ...high, is_active: false, version: 2 }),
    'POST /api/docs/sample.level/c/activate': ok({ ...high, is_active: true, version: 3 }),
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Desactivar' }))

  expect(await screen.findByRole('button', { name: 'Reactivar' })).toBeInTheDocument()
  expect(sent(fetchMock, 'POST', '/api/docs/sample.level/c/deactivate')).toEqual([{ version: 1 }])
  expect(screen.getByText('Inactivo')).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Desactivar' })).not.toBeInTheDocument()
  // A deactivated value cannot be the default.
  expect(screen.queryByRole('button', { name: 'Marcar como predeterminado' })).not.toBeInTheDocument()
  expect(said()).toContain('High se desactivó.')

  await userEvent.click(screen.getByRole('button', { name: 'Reactivar' }))

  expect(await screen.findByRole('button', { name: 'Desactivar' })).toBeInTheDocument()
  expect(sent(fetchMock, 'POST', '/api/docs/sample.level/c/activate')).toEqual([{ version: 2 }])
  expect(said()).toContain('High se reactivó.')
})

test('making a value the default tags it and says it', async () => {
  const fetchMock = open('#/sample.level/c', {
    'GET /api/docs/sample.level/c': ok(high),
    'POST /api/docs/sample.level/c/make-default': ok({ ...high, is_default: true, version: 2 }),
  })

  await userEvent.click(await screen.findByRole('button', { name: 'Marcar como predeterminado' }))

  expect(await screen.findByText('Predeterminado')).toBeInTheDocument()
  expect(sent(fetchMock, 'POST', '/api/docs/sample.level/c/make-default')).toEqual([{ version: 1 }])
  expect(screen.queryByRole('button', { name: 'Marcar como predeterminado' })).not.toBeInTheDocument()
  expect(said()).toContain('High es ahora el predeterminado.')
})

test('while an action asks for something, turning the value off or on waits like the rest', async () => {
  const owned = { ...level, fields: [...level.fields, { name: 'owner_id', label: 'Responsable', type: 'account' as const, required: false, readOnly: false, maxLength: null, options: null, default: null, inList: false }] }
  open('#/sample.level/c', { 'GET /api/docs/sample.level/c': ok({ ...high, owner_id: null }), 'GET /api/docs/sample.level/fields/owner_id/accounts': ok([]) }, owned)
  await userEvent.click(await screen.findByRole('button', { name: 'Asignar' }))

  expect(screen.queryByRole('button', { name: 'Desactivar' })).not.toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Cancelar' }))
  expect(screen.getByRole('button', { name: 'Desactivar' })).toBeInTheDocument()
})

test('the detail of the default offers neither to deactivate it nor to make it the default, and says why', async () => {
  open('#/sample.level/b', { 'GET /api/docs/sample.level/b': ok(medium) })

  expect(await screen.findByText('Para desactivarlo, marca antes otro valor como predeterminado.')).toBeInTheDocument()
  expect(screen.getByText('Predeterminado')).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Desactivar' })).not.toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Marcar como predeterminado' })).not.toBeInTheDocument()
  expect(screen.getByRole('link', { name: 'Editar' })).toBeInTheDocument()
})

test('deactivating a value somebody else changed says so, offers to reload and leaves it active', async () => {
  open('#/sample.level/c', { 'GET /api/docs/sample.level/c': ok(high), 'POST /api/docs/sample.level/c/deactivate': rejected('conflict') })

  await userEvent.click(await screen.findByRole('button', { name: 'Desactivar' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('Otra persona cambió este registro')
  expect(screen.getByRole('button', { name: 'Recargar' })).toBeInTheDocument()
  expect(screen.queryByText('Inactivo')).not.toBeInTheDocument()
})

test('an action the server refuses says why in words', async () => {
  open('#/sample.level/c', { 'GET /api/docs/sample.level/c': ok(high), 'POST /api/docs/sample.level/c/deactivate': rejected('is_default') })

  await userEvent.click(await screen.findByRole('button', { name: 'Desactivar' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('Para desactivarlo, marca antes otro valor como predeterminado.')
})

test('a name the catalog already has is said under the name, and what was typed stays', async () => {
  open('#/sample.level/new', {
    'POST /api/docs/sample.level': rejected('validation', [{ field: 'name', code: 'name_taken' }]),
  })

  await userEvent.type(await screen.findByLabelText(/Name/), 'High')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  expect(await screen.findByText('Ya existe un valor con ese nombre.')).toBeInTheDocument()
  expect(screen.getByLabelText(/Name/)).toHaveValue('High')
  expect(screen.getByLabelText(/Name/)).toHaveAttribute('aria-invalid', 'true')
})

// ---- A field that points at a value of a catalog ----

test('creating offers the active values in the order of the catalog, with the default chosen', async () => {
  const fetchMock = open('#/sample.task/new', {
    [VALUES]: ok(offered(low, medium, high)),
    'POST /api/docs/sample.task': ok(aTask(medium)),
    'GET /api/docs/sample.task/1': ok(aTask(medium)),
  })

  const control = await screen.findByLabelText(/Level/)
  await waitFor(() => expect(control).toHaveValue('b'))

  expect(within(control).getAllByRole('option').map((option) => option.textContent)).toEqual(['Low', 'Medium', 'High'])
  expect(control.tagName).toBe('SELECT')

  await userEvent.type(screen.getByLabelText(/Title/), 'Paint the door')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  await waitFor(() => expect(sent(fetchMock, 'POST', '/api/docs/sample.task')).toEqual([{ title: 'Paint the door', level_id: 'b' }]))
})

test('editing a record whose value was deactivated shows it chosen and marked, next to the active ones, and saving without touching it does not send it', async () => {
  const fetchMock = open('#/sample.task/1/edit', {
    [VALUES]: ok(offered(low, medium, high)),
    'GET /api/docs/sample.task/1': ok(aTask(old)),
    'PATCH /api/docs/sample.task/1': ok(aTask(old, { title: 'Paint the gate', version: 2 })),
  })

  const control = await screen.findByLabelText(/Level/)
  await waitFor(() => expect(within(control).getAllByRole('option')).toHaveLength(4))

  expect(control).toHaveValue('d')
  expect(within(control).getAllByRole('option').map((option) => option.textContent)).toEqual(['Old (inactivo)', 'Low', 'Medium', 'High'])

  await userEvent.clear(screen.getByLabelText(/Title/))
  await userEvent.type(screen.getByLabelText(/Title/), 'Paint the gate')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  await waitFor(() => expect(sent(fetchMock, 'PATCH', '/api/docs/sample.task/1')).toEqual([{ title: 'Paint the gate', version: 1 }]))
})

test('editing with an active value shows it chosen and changing it sends the identifier of the new one', async () => {
  const fetchMock = open('#/sample.task/1/edit', {
    [VALUES]: ok(offered(low, medium, high)),
    'GET /api/docs/sample.task/1': ok(aTask(high)),
    'PATCH /api/docs/sample.task/1': ok(aTask(low, { version: 2 })),
  })

  const control = await screen.findByLabelText(/Level/)
  await waitFor(() => expect(within(control).getAllByRole('option')).toHaveLength(3))
  expect(control).toHaveValue('c')

  await userEvent.selectOptions(control, 'Low')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  await waitFor(() => expect(sent(fetchMock, 'PATCH', '/api/docs/sample.task/1')).toEqual([{ level_id: 'a', version: 1 }]))
})

test('values that cannot be loaded are said, can be asked for again and the form is not saved with the field blank', async () => {
  let alive = false
  const fetchMock = open('#/sample.task/new', {
    [VALUES]: () => {
      if (!alive) throw new TypeError('Failed to fetch')
      return ok(offered(low, medium))
    },
    'POST /api/docs/sample.task': ok(aTask(medium)),
  })

  expect(await screen.findByText('No se pudieron cargar los valores.')).toBeInTheDocument()
  // Nothing spins without end.
  expect(screen.queryByRole('status', { name: /Cargando/ })).not.toBeInTheDocument()

  await userEvent.type(screen.getByLabelText(/Title/), 'Paint the door')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  expect(sent(fetchMock, 'POST', '/api/docs/sample.task')).toEqual([])

  alive = true
  await userEvent.click(screen.getByRole('button', { name: 'Reintentar' }))

  await waitFor(() => expect(screen.getByLabelText(/Level/)).toHaveValue('b'))
})

// ---- How a value is shown in a record ----

test('a record shows its value by name, as a tag of its tone, in the list and in the detail, and never its identifier', async () => {
  open('#/sample.task', {
    'GET /api/docs/sample.task': ok([aTask(high), aTask(medium, { id: '2', title: 'Sweep' }), aTask(old, { id: '3', title: 'Dust' })]),
    'GET /api/docs/sample.task/1': ok(aTask(high)),
  })

  const rows = await screen.findAllByRole('row')

  const cells = (row: HTMLElement) => within(row).getAllByRole('cell')
  expect(cells(rows[1])[1]).toHaveTextContent(/^High$/)
  expect(cells(rows[1])[1].querySelector('.tag')).toHaveClass('danger')
  // The mark in front of the name is not announced.
  expect(cells(rows[1])[1].querySelector('.tag .dot')).toHaveAttribute('aria-hidden', 'true')
  // A neutral one is plain text; a deactivated one, as before it was.
  expect(cells(rows[2])[1]).toHaveTextContent(/^Medium$/)
  expect(cells(rows[2])[1].querySelector('.tag')).toBeNull()
  expect(cells(rows[3])[1].querySelector('.tag')).toHaveClass('warning')
  expect(cells(rows[3])[1]).toHaveTextContent(/^Old$/)

  await userEvent.click(screen.getByRole('link', { name: 'Paint the door' }))

  const term = await screen.findByText('Level', { selector: 'dt' })
  expect(term.nextElementSibling).toHaveTextContent(/^High$/)
  expect(term.nextElementSibling!.querySelector('.tag')).toHaveClass('danger')
})

test('a tone the interface does not know is never made a class', async () => {
  open('#/sample.task', { 'GET /api/docs/sample.task': ok([aTask({ ...high, tone: 'danger evil' })]) })

  const rows = await screen.findAllByRole('row')

  expect(within(rows[1]).getAllByRole('cell')[1]).toHaveTextContent(/^High$/)
  expect(rows[1].querySelector('.tag')).toBeNull()
})

// ---- What the reviews of the change asked for (design.md, decision 21)

test('a move that was saved and whose list cannot be read again reloads the screen and does not say it failed', async () => {
  let asked = 0
  open('#/sample.level', {
    [LEVELS]: () => {
      asked += 1
      if (asked === 2) throw new TypeError('Failed to fetch')
      return ok(asked === 1 ? [low, medium, high] : [low, { ...high, position: 2, version: 2 }, { ...medium, position: 3, version: 2 }])
    },
    'POST /api/docs/sample.level/c/move': ok({ ...high, position: 2, version: 2 }),
  })
  await screen.findAllByRole('row')

  await userEvent.click(screen.getByRole('button', { name: 'Subir High' }))

  await waitFor(() => expect(screen.getAllByRole('row').slice(1).map((row) => within(row).getByRole('link').textContent)).toEqual(['Low', 'High', 'Medium']))
  expect(screen.queryByText('No se pudo guardar. Inténtalo de nuevo.')).not.toBeInTheDocument()
})

test('a move that fails leaves the cursor on its button, which is never taken out of reach', async () => {
  let answer: (value: unknown) => void = () => {}
  open('#/sample.level', {
    [LEVELS]: ok([low, medium, high]),
    'POST /api/docs/sample.level/c/move': () => new Promise((resolve) => (answer = resolve)),
  })
  await screen.findAllByRole('row')
  const button = screen.getByRole('button', { name: 'Subir High' })

  await userEvent.click(button)

  // While it travels the button says it is busy, and stays where the keyboard finds it.
  expect(button).toHaveAttribute('aria-disabled', 'true')
  expect(button).not.toBeDisabled()
  answer(rejected('conflict'))
  expect(await screen.findByRole('alert')).toHaveTextContent('Otra persona cambió este registro')
  expect(button).toHaveFocus()
  expect(button).not.toHaveAttribute('aria-disabled')
})

test('a field that may stay empty and whose values cannot be loaded does not let the form be saved either', async () => {
  const loose: DocumentDescription = {
    ...task,
    fields: [field('title', 'Title', 'text', { required: true }), field('level_id', 'Level', 'reference', { reference: 'sample.level' })],
  }
  const fetchMock = open('#/sample.task/new', {
    'GET /api/meta/sample.task': ok(loose),
    [VALUES]: () => {
      throw new TypeError('Failed to fetch')
    },
    'POST /api/docs/sample.task': ok(aTask(medium)),
  })

  expect(await screen.findByText('No se pudieron cargar los valores.')).toBeInTheDocument()
  await userEvent.type(screen.getByLabelText(/Title/), 'Paint the door')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  expect(sent(fetchMock, 'POST', '/api/docs/sample.task')).toEqual([])
  expect(screen.getByRole('button', { name: 'Reintentar' })).toHaveFocus()
})

test('a form is not sent while the values of a reference are still on their way, and no notice outlives a retry', async () => {
  const loose: DocumentDescription = {
    ...task,
    fields: [field('title', 'Title', 'text', { required: true }), field('level_id', 'Level', 'reference', { reference: 'sample.level' })],
  }
  let arrive: (value: unknown) => void = () => {}
  let asked = 0
  const fetchMock = open('#/sample.task/new', {
    'GET /api/meta/sample.task': ok(loose),
    [VALUES]: () => {
      asked += 1
      if (asked === 1) throw new TypeError('Failed to fetch')
      return new Promise((resolve) => (arrive = resolve))
    },
    'POST /api/docs/sample.task': ok(aTask(medium)),
  })
  await screen.findByText('No se pudieron cargar los valores.')
  await userEvent.type(screen.getByLabelText(/Title/), 'Paint the door')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))
  // What says why is beside the field: the form adds no notice of its own to take away later.
  expect(screen.queryByText('Hay datos por corregir.')).not.toBeInTheDocument()

  await userEvent.click(screen.getByRole('button', { name: 'Reintentar' }))
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))
  expect(sent(fetchMock, 'POST', '/api/docs/sample.task')).toEqual([])

  expect(screen.getByRole('status')).toHaveTextContent('Cargando valores…')
  // While they are on their way the button says so, and stays within reach.
  expect(screen.getByRole('button', { name: 'Guardar' })).toHaveAttribute('aria-disabled', 'true')
  arrive(ok([{ id: 'b', name: 'Medium', tone: 'neutral', isDefault: true }]))
  await screen.findByRole('option', { name: 'Medium' })
  await waitFor(() => expect(screen.getByRole('button', { name: 'Guardar' })).not.toHaveAttribute('aria-disabled'))
  expect(screen.queryByText('Cargando valores…')).not.toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))
  await waitFor(() => expect(sent(fetchMock, 'POST', '/api/docs/sample.task')).toHaveLength(1))
})
