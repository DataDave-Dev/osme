// SPDX-License-Identifier: LGPL-3.0-or-later
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import App from './App'
import { account, frame, grants, ok, record, rejected, request, serve } from './test-helpers'
import type { DocumentDescription } from './api'
import { setLanguage } from './messages'

const DESCRIPTION = 'GET /api/meta/sample.request'
const LIST = 'GET /api/docs/sample.request'
const CREATE = 'POST /api/docs/sample.request'
// Record 1 is there for the tests that create it: once saved, the screen is its detail.
const base = { ...frame(), [DESCRIPTION]: ok(request), 'GET /api/docs/sample.request/1': ok(record('1', 'One')) }

function open(hash: string) {
  window.location.hash = hash
  render(<App />)
}

test('the list shows the records in the order received, with the columns of the description', async () => {
  serve({ ...base, [LIST]: ok([record('2', 'Newest', 'two'), record('1', 'Oldest')]) })
  open('#/sample.request')

  // An answer that comes quickly shows nothing of loading: nothing blinks.
  expect(screen.queryByRole('status')).not.toBeInTheDocument()
  const rows = await screen.findAllByRole('row')

  expect(within(rows[0]).getAllByRole('columnheader').map((th) => th.textContent)).toEqual(['Subject', 'Kind', 'Created'])
  expect(within(rows[1]).getAllByRole('cell').map((td) => td.textContent).slice(0, 2)).toEqual(['Newest', 'Second kind'])
  expect(within(rows[2]).getByRole('link', { name: 'Oldest' })).toHaveAttribute('href', '#/sample.request/1')
  expect(screen.queryByRole('status')).not.toBeInTheDocument()
})

test.each([
  { count: 100, says: true },
  { count: 99, says: false },
])('a list of $count records says it shows the most recent ones only when it is as long as the server delivers', async ({ count, says }) => {
  serve({ ...base, [LIST]: ok(Array.from({ length: count }, (_, i) => record(String(i), `Request ${i}`))) })
  open('#/sample.request')

  expect(await screen.findAllByRole('row')).toHaveLength(count + 1)
  expect(screen.queryAllByText('Se muestran los 100 más recientes.')).toHaveLength(says ? 1 : 0)
})

test('with nothing installed the first document opens by itself', async () => {
  serve({ ...base, [LIST]: ok([record('1', 'Only')]) })
  open('')

  expect(await screen.findByRole('cell', { name: 'Only' })).toBeInTheDocument()
})

test('an empty list says so and offers to create the first one', async () => {
  serve({ ...base, [LIST]: ok([]) })
  open('#/sample.request')

  expect(await screen.findByText('Todavía no hay ninguno.')).toBeInTheDocument()
  expect(screen.getByRole('link', { name: 'Crear el primero' })).toHaveAttribute('href', '#/sample.request/new')
  expect(screen.queryByRole('table')).not.toBeInTheDocument()
})

test('when the server does not answer the list says so and retries on request', async () => {
  let alive = false
  serve({
    ...base,
    [LIST]: () => {
      if (!alive) throw new TypeError('Failed to fetch')
      return ok([record('1', 'Back again')])
    },
  })
  open('#/sample.request')

  expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo hablar con el servidor')
  // A screen with nothing else to show says it centred, not as a band above the content.
  expect(screen.getByRole('alert')).toHaveClass('screen-message', 'danger')
  expect(screen.queryByRole('status')).not.toBeInTheDocument()

  alive = true
  await userEvent.click(screen.getByRole('button', { name: 'Reintentar' }))

  expect(await screen.findByRole('cell', { name: 'Back again' })).toBeInTheDocument()
})

test('the form has one control per writable field, of the right kind, with the required ones marked', async () => {
  serve(base)
  open('#/sample.request/new')

  expect(await screen.findByRole('textbox', { name: 'Subject' })).toBeRequired()
  expect(screen.queryByText(/obligatorio/)).not.toBeInTheDocument()
  // One asterisk per required field: Subject and Kind, not Notes.
  expect(screen.getAllByText('*')).toHaveLength(2)
  expect(screen.getByRole('textbox', { name: 'Notes' }).tagName).toBe('TEXTAREA')
  expect(screen.getByRole('combobox', { name: 'Kind' })).toHaveValue('one')
  expect(screen.queryByLabelText(/Created/)).not.toBeInTheDocument()
})

test('creating is a screen of its own: the list is not there, and cancelling goes back to it', async () => {
  serve({ ...base, [LIST]: ok([record('1', 'Only')]) })
  open('#/sample.request')
  await userEvent.click(await screen.findByRole('link', { name: 'Nuevo' }))

  expect(await screen.findByLabelText('Subject')).toBeInTheDocument()
  expect(screen.queryByRole('table')).not.toBeInTheDocument()

  await userEvent.click(screen.getByRole('link', { name: 'Cancelar' }))
  expect(await screen.findByRole('table')).toBeInTheDocument()
  expect(screen.queryByLabelText('Subject')).not.toBeInTheDocument()
})

test('an accepted record opens the detail of the record just created, and going back shows it on top of the list', async () => {
  const records = [record('1', 'Older')]
  const fetchMock = serve({
    ...base,
    [LIST]: () => ok(records),
    [CREATE]: () => {
      records.unshift(record('2', 'Brand new', 'two'))
      return ok(records[0])
    },
    'GET /api/docs/sample.request/2': () => ok(records[0]),
  })
  open('#/sample.request/new')

  await userEvent.type(await screen.findByLabelText(/Subject/), 'Brand new')
  await userEvent.type(screen.getByLabelText('Notes'), 'Some detail')
  await userEvent.selectOptions(screen.getByLabelText(/Kind/), 'two')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  // The detail of the new record, with its data and the way back to the list in sight.
  await waitFor(() => expect(window.location.hash).toBe('#/sample.request/2'))
  expect(await screen.findByText('Brand new')).toBeInTheDocument()
  expect(screen.getByText('Second kind')).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Guardar' })).not.toBeInTheDocument()
  const sent = fetchMock.mock.calls.find(([, init]) => init?.method === 'POST')![1]!
  expect(JSON.parse(sent.body as string)).toEqual({ subject: 'Brand new', notes: 'Some detail', kind: 'two' })

  await userEvent.click(screen.getByRole('link', { name: 'Volver a la lista' }))
  const rows = await screen.findAllByRole('row')
  expect(rows[1]).toHaveTextContent('Brand new')
  expect(rows[2]).toHaveTextContent('Older')
})

test('an accepted record of a document that takes comments opens its detail too', async () => {
  serve({
    ...base,
    [DESCRIPTION]: ok({ ...request, comments: true, attachments: true, canComment: true }),
    [CREATE]: ok(record('2', 'Brand new')),
    'GET /api/docs/sample.request/2': ok(record('2', 'Brand new')),
    'GET /api/docs/sample.request/2/comments': ok({ items: [], hasMore: false }),
    'GET /api/docs/sample.request/2/attachments': ok([]),
  })
  open('#/sample.request/new')

  await userEvent.type(await screen.findByLabelText(/Subject/), 'Brand new')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  await waitFor(() => expect(window.location.hash).toBe('#/sample.request/2'))
  expect(await screen.findByText('Brand new')).toBeInTheDocument()
  expect(screen.getByRole('link', { name: 'Volver a la lista' })).toBeInTheDocument()
})

test('a rejected record marks the field with the reason and keeps what was typed', async () => {
  serve({
    ...base,
    [CREATE]: rejected('validation', [
      { field: 'subject', code: 'too_long', maxLength: 50, options: null },
      { field: 'kind', code: 'invalid_option', maxLength: null, options: ['one', 'two'] },
    ]),
  })
  open('#/sample.request/new')

  await userEvent.type(await screen.findByLabelText('Notes'), 'Do not lose me')
  await userEvent.type(screen.getByLabelText('Subject'), 'Too much')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  const subject = await screen.findByRole('textbox', { name: /Subject/, description: 'Máximo 50 caracteres.' })
  expect(subject).toBeInvalid()
  expect(subject).toHaveFocus()
  expect(screen.getByLabelText(/Kind/)).toHaveAccessibleDescription('Elige una de estas: First kind, Second kind.')
  expect(screen.getByLabelText('Notes')).toHaveValue('Do not lose me')
  expect(screen.getByLabelText('Notes')).not.toBeInvalid()
  expect(screen.getByRole('button', { name: 'Guardar' })).not.toHaveAttribute('aria-disabled')
  expect(window.location.hash).toBe('#/sample.request/new')
})

test('a record without something required is not sent: the field says so, takes the cursor and clears once filled', async () => {
  const fetchMock = serve({ ...base, [LIST]: ok([record('1', 'Now yes')]), [CREATE]: ok(record('1', 'Now yes')) })
  open('#/sample.request/new')

  await userEvent.type(await screen.findByLabelText('Notes'), 'Do not lose me')
  await userEvent.type(screen.getByLabelText('Subject'), '   ')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  const subject = screen.getByLabelText('Subject')
  expect(subject).toBeInvalid()
  expect(subject).toHaveAccessibleDescription('Este dato es obligatorio.')
  expect(subject).toHaveFocus()
  expect(screen.getByRole('alert')).toHaveTextContent('Hay datos por corregir.')
  expect(screen.getByLabelText('Notes')).toHaveValue('Do not lose me')
  expect(screen.getByRole('button', { name: 'Guardar' })).not.toHaveAttribute('aria-disabled')
  expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(0)

  await userEvent.type(subject, 'Now yes')
  expect(subject).not.toBeInvalid()
  // With the last mark goes the notice of the form.
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))
  await waitFor(() => expect(window.location.hash).toBe('#/sample.request/1'))
})

test('a required list without a default value sends the option it shows', async () => {
  const [subject, notes, kind, created] = request.fields
  const withoutDefault: DocumentDescription = { ...request, fields: [subject!, notes!, { ...kind!, default: null }, created!] }
  const fetchMock = serve({ ...base, [DESCRIPTION]: ok(withoutDefault), [LIST]: ok([record('1', 'Chosen')]), [CREATE]: ok(record('1', 'Chosen')) })
  open('#/sample.request/new')

  await userEvent.type(await screen.findByLabelText('Subject'), 'Chosen')
  expect(screen.getByRole('combobox', { name: 'Kind' })).toHaveValue('one')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  await waitFor(() => expect(window.location.hash).toBe('#/sample.request/1'))
  const sent = fetchMock.mock.calls.find(([, init]) => init?.method === 'POST')![1]!
  expect(JSON.parse(sent.body as string)).toMatchObject({ subject: 'Chosen', kind: 'one' })
})

test('a required field the form has no control for does not hold it back, and what the server says of it is shown', async () => {
  const due = { ...request.fields[3]!, name: 'due_at', label: 'Due', required: true, readOnly: false }
  const withDue: DocumentDescription = { ...request, fields: [...request.fields, due] }
  const fetchMock = serve({ ...base, [DESCRIPTION]: ok(withDue), [CREATE]: rejected('validation', [{ field: 'due_at', code: 'required', maxLength: null, options: null }]) })
  open('#/sample.request/new')

  await userEvent.type(await screen.findByLabelText('Subject'), 'With a date')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  // The notice names the field: there is no control to say it under.
  expect(await screen.findByRole('alert')).toHaveTextContent('Due: Este dato es obligatorio.')
  expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(1)
})

test('saving twice in a row creates a single record', async () => {
  let finish: (answer: unknown) => void = () => {}
  const fetchMock = serve({
    ...base,
    [LIST]: ok([record('1', 'Once')]),
    [CREATE]: () => new Promise((resolve) => (finish = resolve)),
  })
  open('#/sample.request/new')
  await userEvent.type(await screen.findByLabelText(/Subject/), 'Once')

  await userEvent.dblClick(screen.getByRole('button', { name: 'Guardar' }))
  await userEvent.keyboard('{Enter}')

  expect(screen.getByRole('button', { name: 'Guardando…' })).toHaveAttribute('aria-disabled', 'true')
  expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(1)

  finish(ok(record('1', 'Once')))
  await waitFor(() => expect(window.location.hash).toBe('#/sample.request/1'))
})

test('when saving fails without a reason the form says so and can be sent again', async () => {
  serve({ ...base, [CREATE]: rejected('internal') })
  open('#/sample.request/new')
  await userEvent.type(await screen.findByLabelText(/Subject/), 'Kept')

  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

  expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo guardar')
  expect(screen.getByLabelText(/Subject/)).toHaveValue('Kept')
  expect(screen.getByRole('button', { name: 'Guardar' })).not.toHaveAttribute('aria-disabled')
})

test('a record opens with all its fields, and one that does not exist says so', async () => {
  serve({
    ...base,
    'GET /api/docs/sample.request/1': ok({ ...record('1', 'Whole', 'two'), notes: 'Every detail' }),
    'GET /api/docs/sample.request/9': rejected('not_found'),
  })
  open('#/sample.request/1')

  expect(await screen.findByText('Every detail')).toBeInTheDocument()
  expect(screen.getAllByRole('term').map((dt) => dt.textContent)).toEqual(['Subject', 'Notes', 'Kind', 'Created'])
  expect(screen.queryByRole('table')).not.toBeInTheDocument()

  window.location.hash = '#/sample.request/9'
  expect(await screen.findByRole('alert')).toHaveTextContent('No se encontró')
  expect(screen.getByRole('alert')).toHaveClass('screen-message', 'warning')
})

test('a refusal for lack of permission is said in the language in sight, without its code', async () => {
  setLanguage('en')
  const visitor = account({ isAdministrator: false, permissions: grants('sample.request.read') })
  serve({ ...base, ...frame(visitor), [LIST]: ok([record('1', 'Only')]) })
  open('#/sample.request/new')

  const refused = await screen.findByRole('alert')
  expect(refused).toHaveTextContent(/^Your account does not have permission for this\.$/)
})

test('a permission lost with the form open is said in the language in sight, and what was typed stays', async () => {
  setLanguage('en')
  serve({ ...base, [LIST]: ok([]), [CREATE]: rejected('forbidden') })
  open('#/sample.request/new')
  await userEvent.type(await screen.findByLabelText('Subject'), 'Sin luz')

  await userEvent.click(screen.getByRole('button', { name: 'Save' }))

  const refused = await screen.findByRole('alert')
  expect(refused).toHaveTextContent('Your account does not have permission for this.')
  expect(refused).not.toHaveTextContent(/forbidden|permiso/)
  expect(screen.getByLabelText('Subject')).toHaveValue('Sin luz')
})
