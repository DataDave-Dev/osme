// SPDX-License-Identifier: LGPL-3.0-or-later
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import App from './App'
import { account, everything, frame, grants, ok, serve } from './test-helpers'

// The change log of the installation (specs/bitacora-de-cambios; change 0-3-1, decisions 7, 8, 15.9 and 15.10).

const LOG = '/api/change-log'
const entries = [
  {
    id: 'c2', occurredAt: '2026-11-28T10:00:00Z', action: 'update', by: 'Bea Tech', document: { key: 'sample.request', label: 'Request' },
    recordId: '019a0000-0000-7000-8000-000000000001', changes: [{ field: 'kind', label: 'Kind', old: 'First kind', new: 'Second kind' }],
  },
  {
    id: 'c1', occurredAt: '2026-11-27T15:30:00Z', action: 'create', by: 'system', document: { key: 'other.thing', label: 'Thing' },
    recordId: '019a0000-0000-7000-8000-000000000002', changes: [{ field: 'name', label: 'Name', old: null, new: 'Born' }],
  },
]
const log = { entries, documents: [{ key: 'other.thing', label: 'Thing' }, { key: 'sample.request', label: 'Request' }] }

function open(permissions = [...everything, ...grants('core.change_log', 'core.change_log_export')]) {
  const fetchMock = serve({ ...frame(account({ permissions })), [`GET ${LOG}`]: ok(log) })
  // Any filter answers the same: what is checked is what was asked for.
  fetchMock.mockImplementation(async (url: string) => {
    if (url.startsWith(`${LOG}?`)) return { json: async () => ok(log) } as Response
    const routes: Record<string, unknown> = { ...frame(account({ permissions })), [LOG]: ok(log) }
    const answer = routes[`GET ${url}`] ?? routes[url]
    if (answer === undefined) throw new TypeError(`No route for ${url}`)
    return { json: async () => answer } as Response
  })
  window.location.hash = '#/change-log'
  render(<App />)
  return fetchMock
}

test('whoever has the view finds the change log in the navigation and sees the changes of every document', async () => {
  open()

  const rows = await screen.findAllByRole('row')
  expect(within(screen.getByRole('navigation', { name: 'Secciones' })).getByRole('link', { name: 'Bitácora' })).toHaveAttribute('href', '#/change-log')
  expect(within(rows[0]).getAllByRole('columnheader').map((th) => th.textContent)).toEqual(['Fecha', 'Cuenta', 'Documento', 'Registro', 'Acción', 'Cambios'])
  expect(within(rows[1]).getAllByRole('cell').map((td) => td.textContent).slice(1)).toEqual(
    ['Bea Tech', 'Request', '00000001', 'Edición', 'Kind: First kind → Second kind'])
  expect(within(rows[2]).getAllByRole('cell').map((td) => td.textContent).slice(1)).toEqual(['system', 'Thing', '00000002', 'Alta', 'Name: Born'])
  expect(within(rows[1]).getByRole('link')).toHaveAttribute('href', '#/sample.request/019a0000-0000-7000-8000-000000000001')
  // A reader hears which record the link leads to, not eight loose characters.
  expect(within(rows[1]).getByRole('link')).toHaveAccessibleName('Request 019a0000-0000-7000-8000-000000000001')
  expect(rows[1].querySelector('time')).toHaveAttribute('datetime', '2026-11-28T10:00:00Z')
})

test('the filters ask the server for one document and for a range of whole days', async () => {
  const fetchMock = open()
  await screen.findAllByRole('row')

  await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Documento' }), 'Request')
  await userEvent.type(screen.getByLabelText('Desde'), '2026-11-27')
  await userEvent.type(screen.getByLabelText('Hasta'), '2026-11-28')

  // From the start of the first day to the start of the day after the last, in the time of whoever looks.
  const from = encodeURIComponent(new Date(2026, 10, 27).toISOString())
  const to = encodeURIComponent(new Date(2026, 10, 29).toISOString())
  await waitFor(() => expect(fetchMock.mock.calls.map(([url]) => url)).toContain(`${LOG}?document=sample.request&from=${from}&to=${to}`))
  expect(within(screen.getByRole('combobox', { name: 'Documento' })).getAllByRole('option').map((o) => o.textContent)).toEqual(['Todos', 'Thing', 'Request'])
  const tz = Intl.DateTimeFormat().resolvedOptions().timeZone
  const extra = `lang=es${tz ? `&tz=${encodeURIComponent(tz)}` : ''}`
  expect(screen.getByRole('link', { name: 'Exportar CSV' })).toHaveAttribute('href', `${LOG}/export?document=sample.request&from=${from}&to=${to}&${extra}`)
  expect(screen.getByRole('link', { name: 'Exportar Excel' })).toHaveAttribute('href', `${LOG}/export.xlsx?document=sample.request&from=${from}&to=${to}&${extra}`)
})

test('exporting is offered only to whoever has that permission', async () => {
  open([...everything, ...grants('core.change_log')])

  await screen.findAllByRole('row')
  expect(screen.queryByRole('link', { name: 'Exportar CSV' })).not.toBeInTheDocument()
  expect(screen.queryByRole('link', { name: 'Exportar Excel' })).not.toBeInTheDocument()
})

test('with the permission the export is a link to the file of what the filters show', async () => {
  open()

  await screen.findAllByRole('row')
  const tz = Intl.DateTimeFormat().resolvedOptions().timeZone
  const extra = `lang=es${tz ? `&tz=${encodeURIComponent(tz)}` : ''}`
  expect(screen.getByRole('link', { name: 'Exportar CSV' })).toHaveAttribute('href', `${LOG}/export?${extra}`)
  expect(screen.getByRole('link', { name: 'Exportar CSV' })).toHaveAttribute('download')
  // The formatted workbook is the main one; the plain file stays for whoever feeds it to another tool.
  expect(screen.getByRole('link', { name: 'Exportar Excel' })).toHaveAttribute('href', `${LOG}/export.xlsx?${extra}`)
  expect(screen.getByRole('link', { name: 'Exportar Excel' })).toHaveAttribute('download')
  expect(screen.getByRole('link', { name: 'Exportar Excel' })).toHaveClass('primary')
})

test('without the view the change log is neither in the navigation nor at its address', async () => {
  const fetchMock = open(everything)

  expect(await screen.findByRole('alert')).toHaveTextContent('No se encontró lo que buscas.')
  expect(within(screen.getByRole('navigation', { name: 'Secciones' })).queryByRole('link', { name: 'Bitácora' })).not.toBeInTheDocument()
  expect(fetchMock.mock.calls.filter(([url]) => String(url).startsWith(LOG))).toHaveLength(0)
})

test('a filter that matches nothing says so', async () => {
  const fetchMock = serve({ ...frame(account({ permissions: [...everything, ...grants('core.change_log')] })), [`GET ${LOG}`]: ok({ entries: [], documents: log.documents }) })
  window.location.hash = '#/change-log'
  render(<App />)

  expect(await screen.findByText('No hay cambios que mostrar.')).toBeInTheDocument()
  expect(screen.queryByRole('table')).not.toBeInTheDocument()
  expect(fetchMock).toHaveBeenCalled()
})
