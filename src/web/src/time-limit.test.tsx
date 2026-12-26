// SPDX-License-Identifier: LGPL-3.0-or-later
import { act, render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, expect, test, vi } from 'vitest'
import App from './App'
import { api } from './api'
import { frame, ok, record, request, serve, signedOut } from './test-helpers'

// A server that takes a request and never answers (issue #32): every request has a limit, what was
// typed stays and it can be tried again. A change that was cut short may have been saved, and it is said.

const MAYBE_SAVED = 'El servidor tardó demasiado en responder. Puede que sí se haya guardado: revísalo antes de volver a intentarlo.'
const NO_ANSWER = 'No se pudo hablar con el servidor. Revisa que esté encendido e inténtalo de nuevo.'
const LIST = 'GET /api/docs/sample.request'
const CREATE = 'POST /api/docs/sample.request'
const DESCRIPTION = 'GET /api/meta/sample.request'
const never = () => new Promise(() => {})

let limits: { ms: number; reach: () => void }[]
beforeEach(() => {
  limits = []
  vi.spyOn(AbortSignal, 'timeout').mockImplementation((ms) => {
    const limit = new AbortController()
    limits.push({ ms, reach: () => limit.abort(new DOMException('The operation timed out.', 'TimeoutError')) })
    return limit.signal
  })
})

const reachLast = () => act(async () => limits.at(-1)!.reach())

function open(hash: string, routes: Record<string, unknown>) {
  const fetchMock = serve({ ...frame(), [DESCRIPTION]: ok(request), ...routes })
  window.location.hash = hash
  render(<App />)
  return fetchMock
}

test('an answer is waited for half a minute, and a file that goes up has five', async () => {
  serve({ 'GET /api/users': ok([]), 'POST /api/docs/a.b/1/attachments': ok({}) })

  await api.users()
  await api.attach('a.b', '1', new File(['x'], 'x.txt'), false)

  expect(limits.map((limit) => limit.ms)).toEqual([30_000, 300_000])
})

test('a form with no answer keeps what was typed, says it may have been saved and can be sent again', async () => {
  let answer: () => unknown = never
  const fetchMock = open('#/sample.request/new', { [CREATE]: () => answer(), 'GET /api/docs/sample.request/7': ok(record('7', 'Kept')) })
  await userEvent.type(await screen.findByLabelText(/Subject/), 'Kept')
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))
  await reachLast()

  expect(await screen.findByRole('alert')).toHaveTextContent(MAYBE_SAVED)
  expect(screen.getByLabelText(/Subject/)).toHaveValue('Kept')

  answer = () => ok(record('7', 'Kept'))
  await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))
  await waitFor(() => expect(window.location.hash).toBe('#/sample.request/7'))
  expect(fetchMock.mock.calls.filter(([, init]) => init?.method === 'POST')).toHaveLength(2)
})

test('a screen with no answer says so and offers to try again', async () => {
  let answer: () => unknown = never
  open('#/sample.request', { [LIST]: () => answer() })
  await screen.findByRole('navigation', { name: 'Secciones' })
  await waitFor(() => expect(limits.length).toBeGreaterThan(3))
  await act(async () => limits.forEach((limit) => limit.reach()))

  expect(await screen.findByText(NO_ANSWER)).toBeInTheDocument()
  answer = () => ok([record('1', 'Only')])
  await userEvent.click(screen.getByRole('button', { name: 'Reintentar' }))
  expect(await screen.findByRole('cell', { name: 'Only' })).toBeInTheDocument()
})

test('a sign-in with no answer saves nothing, so it only says that the server could not be reached', async () => {
  serve({ 'GET /api/session': ok(signedOut), 'POST /api/session': never })
  render(<App />)
  await userEvent.type(await screen.findByLabelText('Usuario'), 'admin')
  await userEvent.type(screen.getByLabelText('Contraseña'), 'Administra-2026!')
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))
  await reachLast()

  expect(await screen.findByRole('alert')).toHaveTextContent(NO_ANSWER)
  expect(screen.getByLabelText('Usuario')).toHaveValue('admin')
  expect(screen.getByLabelText('Contraseña')).toHaveValue('Administra-2026!')
})
