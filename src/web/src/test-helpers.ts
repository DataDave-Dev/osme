// SPDX-License-Identifier: LGPL-3.0-or-later
import { vi } from 'vitest'
import type { DocumentDescription, DocumentRecord, FieldDescription, Grant, PackageSummary, SignedIn } from './api'

const field = (name: string, label: string, type: FieldDescription['type'], rest: Partial<FieldDescription> = {}): FieldDescription => ({
  name, label, type, required: false, readOnly: false, maxLength: null, options: null, default: null, inList: true, ...rest,
})

/** A document the interface has no code for. */
export const request: DocumentDescription = {
  key: 'sample.request',
  label: 'Request',
  package: 'sample',
  fields: [
    field('subject', 'Subject', 'text', { required: true, maxLength: 50 }),
    field('notes', 'Notes', 'long_text', { inList: false }),
    field('kind', 'Kind', 'option', {
      required: true,
      default: 'one',
      options: [{ value: 'one', label: 'First kind' }, { value: 'two', label: 'Second kind' }],
    }),
    field('created_at', 'Created', 'datetime', { readOnly: true }),
  ],
}

export const record = (id: string, subject: string, kind = 'one'): DocumentRecord => ({
  id, version: 1, subject, notes: null, kind, created_at: '2026-11-27T15:30:00Z',
})

export const sampleModule: PackageSummary = { name: 'sample', version: '1.0.0', label: 'Sample module', hasLogo: false }

/** Permissions as "key" or "key:own". */
export const grants = (...keys: string[]): Grant[] =>
  keys.map((key) => (key.endsWith(':own') ? { key: key.slice(0, -4), scope: 'own' } : { key, scope: 'all' }))

export const everything = grants('sample.request.read', 'sample.request.create', 'core.users', 'core.roles', 'core.access_settings')

/** A signed-in account as the server describes it; an administrator unless told otherwise. */
export const account = (over: Partial<SignedIn> = {}): SignedIn => ({
  state: 'signed_in',
  company: { name: 'Acme' },
  setupRequired: false,
  account: { id: 'me', username: 'admin', name: 'Ana Admin', mustChangePassword: false, isSystem: false },
  isAdministrator: true,
  roles: [{ id: 'r-admin', name: 'core.administrator' }],
  permissions: everything,
  ...over,
})

/** What the frame of the application asks for before any screen: the session, the documents and the packages. */
export const frame = (state: unknown = account(), modules: PackageSummary[] = [sampleModule]) => ({
  'GET /api/session': ok(state),
  'GET /api/meta': ok([{ key: request.key, label: request.label, package: request.package }]),
  'GET /api/packages': ok(modules),
})

/** Nobody signed in, as the server says it: the sign-in screen names the company. */
export const signedOut = { state: 'signed_out', company: { name: 'Acme' } }

/** The system account, which has no name of a person; before the initial setup unless told otherwise. */
export const systemAccount = (over: Partial<SignedIn> = {}): SignedIn =>
  account({
    company: null,
    setupRequired: true,
    account: { id: 'sys', username: 'system', name: null, mustChangePassword: false, isSystem: true },
    ...over,
  })

export const ok = (data: unknown) => ({ ok: true, data, error: null })
export const rejected = (code: string, fields: unknown[] = []) => ({ ok: false, data: null, error: { code, fields } })

type Answer = unknown | (() => unknown)

/**
 * Replaces the server: answers by "METHOD /url". A function is called on every request,
 * so it can return a pending promise, throw like a dead network, or change its answer.
 */
export function serve(routes: Record<string, Answer>) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const answer = routes[`${init?.method ?? 'GET'} ${url}`]
    if (answer === undefined) throw new TypeError(`No route for ${url}`)
    // Cut short by the limit of the request, it fails as the browser would.
    const cut = new Promise<never>((_, reject) => init?.signal?.addEventListener('abort', () => reject(init.signal!.reason)))
    const body = await Promise.race([typeof answer === 'function' ? answer() : answer, cut])
    return { json: async () => body } as Response
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

/**
 * After a form was held back with everything empty: the names that carry the required mark and
 * the names that were asked to be filled. They must be the same: one list marks, another stops.
 */
export function markedAndAsked(): [string[], string[]] {
  const names = (controls: Iterable<Element | null>) => [...controls].map((control) => control?.getAttribute('name') ?? '').sort()
  // Marked is what a person sees marked: the control of each field whose label carries the asterisk.
  const marked = [...document.querySelectorAll('.field:has(.required-mark)')].map((field) => field.querySelector('[name]'))
  return [names(marked), names(document.querySelectorAll('[aria-invalid="true"]'))]
}

/** A review does not confirm for half a second after it arrives: this lets that time pass. */
export const readTheReview = () => vi.advanceTimersByTime(500)
