// SPDX-License-Identifier: LGPL-3.0-or-later
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import App from './App'
import type { DocumentDescription, DocumentRecord, FieldDescription, SignedIn } from './api'
import { account, grants, ok, rejected, sampleModule, serve } from './test-helpers'

// Commenting and attaching from the detail of a record (specs/pantallas-genericas; change 0-3-3,
// decisions 20, 23 and 24). The interface has no code for this document.

const field = (name: string, label: string, type: FieldDescription['type'], rest: Partial<FieldDescription> = {}): FieldDescription => ({
  name, label, type, required: false, readOnly: false, maxLength: null, options: null, default: null, inList: true, ...rest,
})

const order: DocumentDescription = {
  key: 'sample.order',
  label: 'Order',
  package: 'sample',
  canUpdate: false,
  canReadHistory: false,
  canComment: true,
  comments: true,
  attachments: true,
  fields: [
    field('title', 'Title', 'text', { required: true }),
    field('status', 'Status', 'state', {
      required: true, readOnly: true, default: 'draft',
      options: [{ value: 'draft', label: 'Draft', tone: 'info' }, { value: 'archived', label: 'Archived', tone: 'neutral' }],
    }),
  ],
  states: [
    { value: 'draft', label: 'Draft', tone: 'info', isInitial: true, isFinal: false },
    { value: 'archived', label: 'Archived', tone: 'neutral', isInitial: false, isFinal: true },
  ],
  transitions: [{ from: 'draft', to: 'archived', label: 'Archive' }],
}

const an = (over: Partial<DocumentRecord> = {}): DocumentRecord => ({ id: '1', version: 1, title: 'Paint the door', status: 'draft', ...over })

const BASE = '/api/docs/sample.order/1'
const RECORD = `GET ${BASE}`
const COMMENTS = `GET ${BASE}/comments`
const COMMENT = `POST ${BASE}/comments`
const FILES = `GET ${BASE}/attachments`
const ATTACH = `POST ${BASE}/attachments`
const ATTACH_WAITING = `POST ${BASE}/attachments?pending=true`
const WAITING = `GET ${BASE}/attachments?pending=true`

const file = (over: Record<string, unknown> = {}) => ({
  id: 'a1', name: 'door.png', size: 48128, createdAt: '2026-11-27T16:00:00Z', by: 'Cleo Client',
  isRemoved: false, removedAt: null, removedBy: null, canRemove: false, ...over,
})
const gone = file({ name: null, isRemoved: true, removedAt: '2026-11-27T17:00:00Z', removedBy: 'Bea Tech' })
const said = (over: Record<string, unknown> = {}) => ({
  id: 'c1', createdAt: '2026-11-27T18:00:00Z', by: 'Cleo Client', body: 'It still fails', isInternal: false, attachments: [], ...over,
})
const talk = (items: unknown[] = []) => ok({ items, hasMore: false })
const png = (name = 'door.png') => new File(['png'], name, { type: 'image/png' })

/** Sees every record of the document, or only its own. */
const seeing = (scope: 'all' | 'own'): SignedIn =>
  account({ isAdministrator: false, permissions: grants(scope === 'all' ? 'sample.order.read' : 'sample.order.read:own') })

function open(routes: Record<string, unknown>, description: DocumentDescription = order, who: SignedIn = seeing('all')) {
  const fetchMock = serve({
    'GET /api/session': ok(who),
    'GET /api/meta': ok([{ key: description.key, label: description.label, package: description.package }]),
    'GET /api/packages': ok([sampleModule]),
    [`GET /api/meta/${description.key}`]: ok(description),
    [RECORD]: ok(an()),
    [COMMENTS]: talk(),
    [FILES]: ok([]),
    [WAITING]: ok([]),
    ...routes,
  })
  window.location.hash = '#/sample.order/1'
  render(<App />)
  return fetchMock
}

const calls = (fetchMock: ReturnType<typeof serve>, method: string, url: string) =>
  fetchMock.mock.calls.filter(([to, init]) => to === url && (init?.method ?? 'GET') === method)
const sent = (fetchMock: ReturnType<typeof serve>, url: string) => calls(fetchMock, 'POST', url).map(([, init]) => JSON.parse(init!.body as string))
const box = () => screen.findByRole('textbox', { name: 'Comentario' })
const conversation = () => screen.getByRole('region', { name: 'Conversación' })
const attachments = () => screen.findByRole('region', { name: 'Adjuntos' })

// ---- The box to comment ----

test('publishing a comment shows it on top of the timeline without reloading, empties the box and says so', async () => {
  let items: unknown[] = [said()]
  const fetchMock = open({
    [COMMENTS]: () => talk(items),
    [COMMENT]: () => {
      items = [said({ id: 'c2', body: 'Fixed now', createdAt: '2026-11-28T09:00:00Z', by: 'Ana Admin' }), ...items]
      return ok(items[0])
    },
  })

  await userEvent.type(await box(), 'Fixed now')
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))

  await waitFor(() => expect(conversation().querySelectorAll('.activity > li')).toHaveLength(2))
  expect(conversation().querySelector('.activity > li')).toHaveTextContent('Fixed now')
  expect(await box()).toHaveValue('')
  expect(screen.getByRole('status')).toHaveTextContent('Comentario publicado.')
  expect(sent(fetchMock, `${BASE}/comments`)).toEqual([{ body: 'Fixed now', internal: false, attachments: [] }])
})

test('whoever sees every record is offered the internal note, and sends it marked', async () => {
  const fetchMock = open({ [COMMENT]: ok(said({ isInternal: true })) })

  await userEvent.type(await box(), 'Between us')
  await userEvent.click(screen.getByRole('checkbox', { name: 'Nota interna' }))
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))

  await waitFor(() => expect(sent(fetchMock, `${BASE}/comments`)).toEqual([{ body: 'Between us', internal: true, attachments: [] }]))
  // The next comment is public again unless marked.
  await waitFor(() => expect(screen.getByRole('checkbox', { name: 'Nota interna' })).not.toBeChecked())
})

test('whoever sees only its own records is not offered the internal note', async () => {
  open({}, order, seeing('own'))

  expect(await box()).toBeInTheDocument()
  expect(screen.queryByRole('checkbox', { name: 'Nota interna' })).not.toBeInTheDocument()
})

test('without the permission to comment the conversation is read, with no box and nothing to attach', async () => {
  open({ [COMMENTS]: talk([said()]), [FILES]: ok([file()]) }, { ...order, canComment: false })

  expect(await screen.findByText('It still fails')).toBeInTheDocument()
  expect(within(await attachments()).getByRole('link', { name: 'Descargar door.png' })).toBeInTheDocument()
  expect(screen.queryByRole('textbox', { name: 'Comentario' })).not.toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Comentar' })).not.toBeInTheDocument()
  expect(screen.queryByLabelText('Adjuntar')).not.toBeInTheDocument()
  expect(screen.queryByRole('button', { name: /Quitar/ })).not.toBeInTheDocument()
})

test('a record in a final state has no box to comment, and its conversation and its files are still there', async () => {
  open({ [RECORD]: ok(an({ status: 'archived' })), [COMMENTS]: talk([said({ attachments: [file({ id: 'a2', name: 'log.txt' })] })]), [FILES]: ok([file()]) })

  expect(await screen.findByText('It still fails')).toBeInTheDocument()
  expect(screen.getByRole('link', { name: 'Descargar log.txt' })).toBeInTheDocument()
  expect(within(await attachments()).getByRole('link', { name: 'Descargar door.png' })).toBeInTheDocument()
  expect(screen.queryByRole('textbox', { name: 'Comentario' })).not.toBeInTheDocument()
  expect(screen.queryByLabelText('Adjuntar')).not.toBeInTheDocument()
})

test('a comment with no text and no files is not sent: the box says so and keeps the cursor', async () => {
  const fetchMock = open({ [COMMENT]: ok(said()) })

  await userEvent.type(await box(), '   ')
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))

  expect(await box()).toHaveAccessibleDescription('Escribe un comentario o adjunta un archivo.')
  expect(await box()).toBeInvalid()
  expect(await box()).toHaveFocus()
  expect(calls(fetchMock, 'POST', `${BASE}/comments`)).toHaveLength(0)

  // Once there is something to say, the box stops asking for it.
  await userEvent.type(await box(), 'Now yes')
  expect(await box()).not.toBeInvalid()
})

test('what the server rejects of a comment is said next to the box, and what was written stays', async () => {
  open({ [COMMENT]: rejected('validation', [{ field: 'body', code: 'too_long', maxLength: 10000 }]) })

  await userEvent.type(await box(), 'Too much')
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))

  await waitFor(async () => expect(await box()).toHaveAccessibleDescription('Máximo 10.000 caracteres.'))
  expect(await box()).toHaveValue('Too much')
  expect(screen.getByRole('button', { name: 'Comentar' })).not.toHaveAttribute('aria-disabled')
})

test('a comment the record no longer takes says why', async () => {
  open({ [COMMENT]: rejected('final') })

  await userEvent.type(await box(), 'Late')
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))

  await waitFor(async () => expect(await box()).toHaveAccessibleDescription('Este registro ya no admite cambios.'))
  expect(await box()).toHaveValue('Late')
})

test('a comment that could not be published says so and can be sent again', async () => {
  open({ [COMMENT]: () => { throw new TypeError('network') } })

  await userEvent.type(await box(), 'Hello')
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))

  await waitFor(async () => expect(await box()).toHaveAccessibleDescription('No se pudo publicar. Inténtalo de nuevo.'))
  expect(screen.getByRole('button', { name: 'Comentar' })).not.toHaveAttribute('aria-disabled')
})

test('a comment the server never answered may have been published: it says so, and what was written stays', async () => {
  const limit = new AbortController()
  open({ [COMMENT]: () => new Promise(() => {}) })
  await userEvent.type(await box(), 'Hello')
  vi.spyOn(AbortSignal, 'timeout').mockReturnValue(limit.signal)
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))
  limit.abort(new DOMException('The operation timed out.', 'TimeoutError'))

  await waitFor(async () => expect(await box()).toHaveAccessibleDescription(/^El servidor tardó demasiado en responder\. Puede que sí se haya guardado/))
  expect(await box()).toHaveValue('Hello')
})

test('commenting twice in a row publishes a single comment', async () => {
  let finish: (answer: unknown) => void = () => {}
  const fetchMock = open({ [COMMENT]: () => new Promise((resolve) => (finish = resolve)) })

  await userEvent.type(await box(), 'Once')
  await userEvent.dblClick(screen.getByRole('button', { name: 'Comentar' }))

  expect(screen.getByRole('button', { name: 'Comentando…' })).toHaveAttribute('aria-disabled', 'true')
  expect(calls(fetchMock, 'POST', `${BASE}/comments`)).toHaveLength(1)

  finish(ok(said({ body: 'Once' })))
  await waitFor(() => expect(screen.getByRole('button', { name: 'Comentar' })).not.toHaveAttribute('aria-disabled'))
})

// ---- Attachments ----

test('the files of the record go in their section: name, size, who, when and the way to download each', async () => {
  open({ [FILES]: ok([file(), file({ id: 'a2', name: 'notes.txt', size: 64, by: null })]) })

  const section = await attachments()
  const [first, second] = await within(section).findAllByRole('listitem')

  const link = within(first!).getByRole('link', { name: 'Descargar door.png' })
  expect(link).toHaveAttribute('href', `${BASE}/attachments/a1`)
  expect(link).toHaveAttribute('download')
  expect(link).toHaveTextContent('door.png')
  expect(first).toHaveTextContent('47 KB')
  expect(first).toHaveTextContent('Cleo Client')
  expect(first!.querySelector('time')).toHaveAttribute('datetime', '2026-11-27T16:00:00Z')
  expect(second).toHaveTextContent('64 B')
  expect(second).toHaveTextContent('Cuenta de sistema')
})

test('the size and the date of a file go to the format of the language, and stay the same instant', async () => {
  open({ [FILES]: ok([file({ size: 1024 * 1.5 })]) })
  const section = await screen.findByRole('region', { name: 'Adjuntos' })
  const row = await within(section).findByRole('listitem')
  const when = () => row.querySelector('time')!
  const inSpanish = when().textContent
  expect(row).toHaveTextContent('1,5 KB')

  await userEvent.click(screen.getByRole('button', { name: 'Ana Admin' }))
  await userEvent.click(screen.getByRole('button', { name: 'English' }))

  expect(row).toHaveTextContent('1.5 KB')
  expect(when().textContent).not.toBe(inSpanish)
  expect(when()).toHaveAttribute('datetime', '2026-11-27T16:00:00Z')
})

test('a section with no files says so', async () => {
  open({})
  expect(await within(await attachments()).findByText('Todavía no hay adjuntos.')).toBeInTheDocument()
})

test('attaching to the record says the file is going up and then shows it, without reloading', async () => {
  let files: unknown[] = []
  let finish: (answer: unknown) => void = () => {}
  const fetchMock = open({ [FILES]: () => ok(files), [ATTACH]: () => new Promise((resolve) => (finish = resolve)) })

  const section = await attachments()
  await userEvent.upload(within(section).getByLabelText('Adjuntar'), png())

  expect(await within(section).findByText('Subiendo door.png…')).toBeInTheDocument()
  const [, init] = calls(fetchMock, 'POST', `${BASE}/attachments`)[0]!
  expect(((init!.body as FormData).get('file') as File).name).toBe('door.png')

  files = [file({ canRemove: true })]
  finish(ok(files[0]))

  expect(await within(section).findByRole('link', { name: 'Descargar door.png' })).toBeInTheDocument()
  expect(within(section).queryByText('Subiendo door.png…')).not.toBeInTheDocument()
  expect(screen.getByRole('status')).toHaveTextContent('Archivo adjuntado: door.png.')
})

test('a file the server rejects says why next to it, and the other files and what was written stay', async () => {
  open({ [FILES]: ok([file()]), [ATTACH]: rejected('validation', [{ field: 'file', code: 'file_type_not_allowed' }]) })

  await userEvent.type(await box(), 'Do not lose me')
  const section = await attachments()
  await userEvent.upload(within(section).getByLabelText('Adjuntar'), new File(['x'], 'virus.exe'))

  const refused = await within(section).findByRole('alert')
  expect(refused).toHaveTextContent('virus.exe')
  expect(refused).toHaveTextContent('Ese tipo de archivo no se permite. Se aceptan: jpg, jpeg, png, gif, webp, pdf, txt, csv, log, docx, xlsx y zip.')
  expect(within(section).getByRole('link', { name: 'Descargar door.png' })).toBeInTheDocument()
  expect(await box()).toHaveValue('Do not lose me')
})

test.each([
  ['file_too_large', 'El archivo pasa de 10 MB.'],
  ['body_too_large', 'El archivo pasa de 10 MB.'],
  ['too_many_attachments', 'Este registro ya tiene todos los adjuntos que admite.'],
  ['final', 'Este registro ya no admite cambios.'],
  ['internal', 'No se pudo subir. Inténtalo de nuevo.'],
])('a file refused with %s says: %s', async (code, sentence) => {
  open({ [ATTACH]: rejected(code) })

  const section = await attachments()
  await userEvent.upload(within(section).getByLabelText('Adjuntar'), png())

  expect(await within(section).findByRole('alert')).toHaveTextContent(sentence)
})

test.each([
  ['file_content_mismatch', 'El contenido no corresponde al tipo del archivo.'],
  ['file_empty', 'El archivo está vacío.'],
  ['file_name_invalid', 'El nombre del archivo no es válido: hasta 255 caracteres y sin carpetas.'],
])('a file rejected with %s says: %s', async (code, sentence) => {
  open({ [ATTACH]: rejected('validation', [{ field: 'file', code }]) })

  const section = await attachments()
  await userEvent.upload(within(section).getByLabelText('Adjuntar'), png())

  expect(await within(section).findByRole('alert')).toHaveTextContent(sentence)
})

test('a file chosen in the box waits for the comment, travels with it and is seen inside it', async () => {
  let items: unknown[] = []
  const waiting = file({ canRemove: true })
  const fetchMock = open({
    [COMMENTS]: () => talk(items),
    [ATTACH_WAITING]: ok(waiting),
    [COMMENT]: () => {
      items = [said({ body: null, attachments: [file(), file({ id: 'a2', name: 'log.txt', size: 64 })] })]
      return ok(items[0])
    },
  })

  await box()
  await userEvent.upload(within(conversation()).getByLabelText('Adjuntar'), png())

  // In the box, not in the section of the record: it is of the comment being written.
  expect(await within(conversation()).findByText('door.png')).toBeInTheDocument()
  expect(within(conversation()).getByText('47 KB')).toBeInTheDocument()
  expect(calls(fetchMock, 'POST', `${BASE}/attachments`)).toHaveLength(0)

  // A file is enough: the text may stay empty.
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))

  await waitFor(() => expect(sent(fetchMock, `${BASE}/comments`)).toEqual([{ body: '', internal: false, attachments: ['a1'] }]))
  const comment = await waitFor(() => {
    const line = conversation().querySelector<HTMLElement>('.activity > li')
    expect(line).not.toBeNull()
    return line!
  })
  expect(within(comment).getByRole('link', { name: 'Descargar door.png' })).toHaveAttribute('href', `${BASE}/attachments/a1`)
  expect(within(comment).getByRole('link', { name: 'Descargar log.txt' })).toHaveAttribute('href', `${BASE}/attachments/a2`)
  // The box is empty again: nothing waits in it.
  expect(within(conversation()).queryByRole('button', { name: 'Quitar door.png' })).not.toBeInTheDocument()
})

test('a file chosen in the box can be discarded before publishing', async () => {
  const fetchMock = open({ [ATTACH_WAITING]: ok(file({ canRemove: true })), [`DELETE ${BASE}/attachments/a1`]: ok({ id: 'a1' }) })

  await box()
  await userEvent.upload(within(conversation()).getByLabelText('Adjuntar'), png())
  await userEvent.click(await within(conversation()).findByRole('button', { name: 'Quitar door.png' }))

  await waitFor(() => expect(within(conversation()).queryByText('door.png')).not.toBeInTheDocument())
  expect(calls(fetchMock, 'DELETE', `${BASE}/attachments/a1`)).toHaveLength(1)
})

test('two submissions in the same instant publish a single comment', async () => {
  let finish: (answer: unknown) => void = () => {}
  const fetchMock = open({ [COMMENT]: () => new Promise((resolve) => (finish = resolve)) })
  await userEvent.type(await box(), 'Once')
  const form = (await box()).closest('form')!

  // Before the screen gets to disable the button: only the door closed within the tick stops the second.
  fireEvent.submit(form)
  fireEvent.submit(form)

  expect(calls(fetchMock, 'POST', `${BASE}/comments`)).toHaveLength(1)
  finish(ok(said({ body: 'Once' })))
  await waitFor(() => expect(screen.getByRole('button', { name: 'Comentar' })).not.toHaveAttribute('aria-disabled'))
})

test('a comment is not published while one of its files is still going up: the box says to wait', async () => {
  let finish: (answer: unknown) => void = () => {}
  const fetchMock = open({ [ATTACH_WAITING]: () => new Promise((resolve) => (finish = resolve)), [COMMENT]: ok(said()) })

  await userEvent.type(await box(), 'With the capture')
  await userEvent.upload(within(conversation()).getByLabelText('Adjuntar'), png())
  await within(conversation()).findByText('Subiendo door.png…')
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))

  expect(await within(conversation()).findByRole('alert')).toHaveTextContent('Espera a que terminen de subir los archivos.')
  expect(await box()).toHaveValue('With the capture')
  // Nothing is wrong with the text: it is not marked.
  expect(await box()).not.toHaveAttribute('aria-invalid')
  expect(calls(fetchMock, 'POST', `${BASE}/comments`)).toHaveLength(0)

  // Once it arrived there is nothing to wait for, and the comment goes, with it.
  finish(ok(file({ canRemove: true })))
  await within(conversation()).findByRole('button', { name: 'Quitar door.png' })
  expect(within(conversation()).queryByRole('alert')).not.toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))
  await waitFor(() => expect(sent(fetchMock, `${BASE}/comments`)).toEqual([{ body: 'With the capture', internal: false, attachments: ['a1'] }]))
})

test('a file that arrives while the comment travels stays in the box for the next one', async () => {
  let publish: (answer: unknown) => void = () => {}
  const fetchMock = open({ [ATTACH_WAITING]: ok(file({ canRemove: true })), [COMMENT]: () => new Promise((resolve) => (publish = resolve)) })

  await userEvent.type(await box(), 'First')
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))
  await userEvent.upload(within(conversation()).getByLabelText('Adjuntar'), png())
  await within(conversation()).findByRole('button', { name: 'Quitar door.png' })
  publish(ok(said({ body: 'First' })))

  await waitFor(() => expect(screen.getByRole('button', { name: 'Comentar' })).not.toHaveAttribute('aria-disabled'))
  expect(within(conversation()).getByRole('button', { name: 'Quitar door.png' })).toBeInTheDocument()
  expect(sent(fetchMock, `${BASE}/comments`)).toEqual([{ body: 'First', internal: false, attachments: [] }])
})

test('a file left waiting that is no longer there is taken off the box all the same', async () => {
  open({ [ATTACH_WAITING]: ok(file({ canRemove: true })), [`DELETE ${BASE}/attachments/a1`]: rejected('not_found') })

  await box()
  await userEvent.upload(within(conversation()).getByLabelText('Adjuntar'), png())
  await userEvent.click(await within(conversation()).findByRole('button', { name: 'Quitar door.png' }))

  await waitFor(() => expect(within(conversation()).queryByText('door.png')).not.toBeInTheDocument())
  expect(within(conversation()).queryByRole('alert')).not.toBeInTheDocument()
  // The line went away with the cursor on it: it is left on the way to choose another file.
  expect(within(conversation()).getByLabelText('Adjuntar')).toHaveFocus()
})

test('the files the account had left waiting are in the box when the record is opened again', async () => {
  const fetchMock = open({ [WAITING]: ok([file({ id: 'w1', name: 'before.png', canRemove: true })]), [COMMENT]: ok(said()) })

  await box()
  expect(await within(conversation()).findByRole('button', { name: 'Quitar before.png' })).toBeInTheDocument()

  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))
  await waitFor(() => expect(sent(fetchMock, `${BASE}/comments`)).toEqual([{ body: '', internal: false, attachments: ['w1'] }]))
})

test('without the permission to comment, or where the document takes no files, nobody asks for files left waiting', async () => {
  const fetchMock = open({}, { ...order, canComment: false })
  await attachments()
  expect(calls(fetchMock, 'GET', `${BASE}/attachments?pending=true`)).toHaveLength(0)
})

test('a file over ten megabytes is not sent: it is named with the reason', async () => {
  const fetchMock = open({})
  const huge = new File(['x'], 'huge.png', { type: 'image/png' })
  Object.defineProperty(huge, 'size', { value: 10 * 1024 * 1024 + 1 })

  const section = await attachments()
  await userEvent.upload(within(section).getByLabelText('Adjuntar'), huge)

  const refusal = await within(section).findByRole('alert')
  expect(refusal).toHaveTextContent('huge.png')
  expect(refusal).toHaveTextContent('El archivo pasa de 10 MB.')
  // Named inside an item of the list, which is still one.
  expect(refusal.closest('li')).not.toHaveAttribute('role')
  expect(calls(fetchMock, 'POST', `${BASE}/attachments`)).toHaveLength(0)
})

test('a comment rejected for its files says why and keeps the text and the files', async () => {
  open({ [ATTACH_WAITING]: ok(file({ canRemove: true })), [COMMENT]: rejected('too_many_attachments') })

  await userEvent.type(await box(), 'With files')
  await userEvent.upload(within(conversation()).getByLabelText('Adjuntar'), png())
  await within(conversation()).findByText('door.png')
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))

  await waitFor(async () => expect(await box()).toHaveAccessibleDescription('Un comentario admite hasta 5 adjuntos.'))
  expect(await box()).toHaveValue('With files')
  expect(within(conversation()).getByText('door.png')).toBeInTheDocument()
})

test('a comment that names a file no longer there says to attach it again', async () => {
  open({ [COMMENT]: rejected('validation', [{ field: 'attachments', code: 'invalid_attachment' }]) })

  await userEvent.type(await box(), 'With a file')
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))

  await waitFor(async () =>
    expect(await box()).toHaveAccessibleDescription('Uno de los archivos ya no está disponible. Quítalo y vuelve a adjuntarlo.'))
})

test('removing a file leaves "Adjunto quitado" in its place, with no way to download it, and says so', async () => {
  let files: unknown[] = [file({ canRemove: true })]
  const fetchMock = open({
    [FILES]: () => ok(files),
    [`DELETE ${BASE}/attachments/a1`]: () => {
      files = [gone]
      return ok({ id: 'a1' })
    },
  })

  const section = await attachments()
  await userEvent.click(await within(section).findByRole('button', { name: 'Quitar door.png' }))

  const [left] = await within(section).findAllByRole('listitem')
  await waitFor(() => expect(within(section).getAllByRole('listitem')[0]).toHaveTextContent('Adjunto quitado'))
  expect(left).toBeDefined()
  const row = within(section).getAllByRole('listitem')[0]!
  expect(row).toHaveTextContent('Bea Tech')
  expect(row.querySelector('time')).toHaveAttribute('datetime', '2026-11-27T17:00:00Z')
  expect(within(section).queryByRole('link')).not.toBeInTheDocument()
  expect(within(section).queryByRole('button', { name: /Quitar/ })).not.toBeInTheDocument()
  expect(screen.getByRole('status')).toHaveTextContent('Adjunto quitado.')
  expect(calls(fetchMock, 'DELETE', `${BASE}/attachments/a1`)).toHaveLength(1)
  // The button went away with the file: the cursor is on the line that took its place.
  expect(row).toHaveFocus()
})

test('asking again for the files and the conversation keeps what was shown while the answer travels', async () => {
  let deliver: (answer: unknown) => void = () => {}
  let asked = 0
  open({
    [FILES]: () => (asked++ === 0 ? ok([file({ canRemove: true })]) : new Promise((resolve) => (deliver = resolve))),
    [COMMENTS]: talk([said()]),
    [`DELETE ${BASE}/attachments/a1`]: ok({ id: 'a1' }),
  })
  const section = await attachments()
  await userEvent.click(await within(section).findByRole('button', { name: 'Quitar door.png' }))

  // The new list has not arrived: the old one is still there, and nothing says "loading".
  await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent('Adjunto quitado.'))
  expect(within(section).getByRole('link', { name: 'Descargar door.png' })).toBeInTheDocument()
  expect(conversation()).toHaveTextContent('It still fails')
  expect(screen.queryByText('Cargando…')).not.toBeInTheDocument()

  deliver(ok([gone]))
  await waitFor(() => expect(within(section).getByRole('listitem')).toHaveTextContent('Adjunto quitado'))
})

test('the same announcement twice in a row is a new one each time', async () => {
  open({ [COMMENT]: ok(said()) })
  await userEvent.type(await box(), 'One')
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))
  await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent('Comentario publicado.'))
  const first = screen.getByRole('status')
  const said1 = first.firstElementChild
  expect(said1).not.toBeNull()

  await userEvent.type(await box(), 'Two')
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))

  // The region is the same one, already known to a screen reader; what it says is a new node.
  await waitFor(() => expect(screen.getByRole('status').firstElementChild).not.toBe(said1))
  expect(screen.getByRole('status')).toBe(first)
  expect(screen.getByRole('status')).toHaveTextContent('Comentario publicado.')
})

test('removing a file the server no longer has leaves it removed, with no failure said', async () => {
  let files: unknown[] = [file({ canRemove: true })]
  open({
    [FILES]: () => ok(files),
    [`DELETE ${BASE}/attachments/a1`]: () => {
      files = [gone]
      return rejected('not_found')
    },
  })
  const section = await attachments()

  await userEvent.click(await within(section).findByRole('button', { name: 'Quitar door.png' }))

  await waitFor(() => expect(within(section).getByRole('listitem')).toHaveTextContent('Adjunto quitado'))
  expect(within(section).queryByRole('alert')).not.toBeInTheDocument()
})

test('while a file left waiting is being discarded nothing else of the box can be sent', async () => {
  let finish: (answer: unknown) => void = () => {}
  const fetchMock = open({
    [WAITING]: ok([file({ id: 'w1', name: 'one.png', canRemove: true }), file({ id: 'w2', name: 'two.png', canRemove: true })]),
    [`DELETE ${BASE}/attachments/w1`]: () => new Promise((resolve) => (finish = resolve)),
    [COMMENT]: ok(said()),
  })
  await box()
  await userEvent.click(await within(conversation()).findByRole('button', { name: 'Quitar one.png' }))

  expect(screen.getByRole('button', { name: 'Comentar' })).toHaveAttribute('aria-disabled', 'true')
  expect(within(conversation()).getByRole('button', { name: 'Quitar two.png' })).toHaveAttribute('aria-disabled', 'true')
  // The one pressed keeps the cursor, and pressing the others does nothing.
  expect(within(conversation()).getByRole('button', { name: 'Quitar one.png' })).toHaveFocus()
  await userEvent.type(await box(), 'Meanwhile')
  await userEvent.click(within(conversation()).getByRole('button', { name: 'Quitar two.png' }))
  expect(within(conversation()).getByRole('button', { name: 'Quitar two.png' })).toHaveFocus()
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))
  expect(calls(fetchMock, 'DELETE', `${BASE}/attachments/w2`)).toHaveLength(0)
  expect(calls(fetchMock, 'POST', `${BASE}/comments`)).toHaveLength(0)

  finish(ok({ id: 'w1' }))
  await waitFor(() => expect(screen.getByRole('button', { name: 'Comentar' })).not.toHaveAttribute('aria-disabled'))
  expect(calls(fetchMock, 'POST', `${BASE}/comments`)).toHaveLength(0)
})

test('a file already published is not brought back to the box by a late list of what waits', async () => {
  let deliver: (answer: unknown) => void = () => {}
  open({
    [WAITING]: () => new Promise((resolve) => (deliver = resolve)),
    [ATTACH_WAITING]: ok(file({ canRemove: true })),
    [COMMENT]: ok(said()),
  })
  await userEvent.type(await box(), 'With it')
  await userEvent.upload(within(conversation()).getByLabelText('Adjuntar'), png())
  await within(conversation()).findByRole('button', { name: 'Quitar door.png' })
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))
  await waitFor(() => expect(within(conversation()).queryByRole('button', { name: 'Quitar door.png' })).not.toBeInTheDocument())

  // The list was put together while the file still waited, and arrives now.
  deliver(ok([file({ canRemove: true }), file({ id: 'w9', name: 'older.png', canRemove: true })]))

  expect(await within(conversation()).findByRole('button', { name: 'Quitar older.png' })).toBeInTheDocument()
  expect(within(conversation()).queryByRole('button', { name: 'Quitar door.png' })).not.toBeInTheDocument()
})

test('a file discarded is not brought back to the box by a late list of what waits', async () => {
  let deliver: (answer: unknown) => void = () => {}
  open({
    [WAITING]: () => new Promise((resolve) => (deliver = resolve)),
    [ATTACH_WAITING]: ok(file({ canRemove: true })),
    [`DELETE ${BASE}/attachments/a1`]: ok({ id: 'a1' }),
  })
  await box()
  await userEvent.upload(within(conversation()).getByLabelText('Adjuntar'), png())
  await userEvent.click(await within(conversation()).findByRole('button', { name: 'Quitar door.png' }))
  await waitFor(() => expect(within(conversation()).queryByRole('button', { name: 'Quitar door.png' })).not.toBeInTheDocument())

  // The list was put together while the file still waited, and arrives now.
  deliver(ok([file({ canRemove: true }), file({ id: 'w9', name: 'older.png', canRemove: true })]))

  expect(await within(conversation()).findByRole('button', { name: 'Quitar older.png' })).toBeInTheDocument()
  expect(within(conversation()).queryByRole('button', { name: 'Quitar door.png' })).not.toBeInTheDocument()
})

test('a file of the box that could not be discarded says so without marking the text, and stays', async () => {
  open({
    [WAITING]: ok([file({ id: 'w1', name: 'one.png', canRemove: true })]),
    [`DELETE ${BASE}/attachments/w1`]: () => Promise.reject(new TypeError('network')),
  })
  await box()

  await userEvent.click(await within(conversation()).findByRole('button', { name: 'Quitar one.png' }))

  expect(await within(conversation()).findByRole('alert')).toHaveTextContent('No se pudo quitar. Inténtalo de nuevo.')
  expect(await box()).not.toHaveAttribute('aria-invalid')
  expect(within(conversation()).getByRole('button', { name: 'Quitar one.png' })).not.toHaveAttribute('aria-disabled')
})

test('while a comment travels the files of the box cannot be discarded', async () => {
  let finish: (answer: unknown) => void = () => {}
  const fetchMock = open({
    [WAITING]: ok([file({ id: 'w1', name: 'one.png', canRemove: true })]),
    [COMMENT]: () => new Promise((resolve) => (finish = resolve)),
    [`DELETE ${BASE}/attachments/w1`]: ok({ id: 'w1' }),
  })
  await userEvent.type(await box(), 'With it')
  await within(conversation()).findByRole('button', { name: 'Quitar one.png' })
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))

  const discard = within(conversation()).getByRole('button', { name: 'Quitar one.png' })
  expect(discard).toHaveAttribute('aria-disabled', 'true')
  await userEvent.click(discard)
  expect(calls(fetchMock, 'DELETE', `${BASE}/attachments/w1`)).toHaveLength(0)
  // Still there to be reached with the keyboard: it never loses the cursor by going away.
  expect(discard).toHaveFocus()

  finish(ok(said()))
  await waitFor(() => expect(screen.getByRole('button', { name: 'Comentar' })).not.toHaveAttribute('aria-disabled'))
})

test('once the cursor was left on a removed file, a later list does not take it back there', async () => {
  let files: unknown[] = [file({ canRemove: true })]
  open({
    [FILES]: () => ok(files),
    [`DELETE ${BASE}/attachments/a1`]: () => {
      files = [gone]
      return ok({ id: 'a1' })
    },
    [COMMENT]: ok(said()),
  })
  const section = await attachments()
  await userEvent.click(await within(section).findByRole('button', { name: 'Quitar door.png' }))
  await waitFor(() => expect(within(section).getAllByRole('listitem')[0]).toHaveFocus())

  // Something else asks for the files again: the cursor stays where the person put it.
  await userEvent.type(await box(), 'Another thing')
  await userEvent.click(screen.getByRole('button', { name: 'Comentar' }))
  await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent('Comentario publicado.'))
  await waitFor(() => expect(screen.getByRole('button', { name: 'Comentar' })).not.toHaveAttribute('aria-disabled'))

  expect(within(section).getAllByRole('listitem')[0]).not.toHaveFocus()
})

test('a file that could not be removed says so next to it and stays', async () => {
  open({ [FILES]: ok([file({ canRemove: true })]), [`DELETE ${BASE}/attachments/a1`]: rejected('internal') })

  const section = await attachments()
  await userEvent.click(await within(section).findByRole('button', { name: 'Quitar door.png' }))

  expect(await within(section).findByRole('alert')).toHaveTextContent('No se pudo quitar. Inténtalo de nuevo.')
  expect(within(section).getByRole('link', { name: 'Descargar door.png' })).toBeInTheDocument()
})

test('removing is offered only on the files the server says the account may remove', async () => {
  open({
    [FILES]: ok([file({ canRemove: true }), file({ id: 'a2', name: 'theirs.png' })]),
    [COMMENTS]: talk([said({ attachments: [file({ id: 'a3', name: 'mine.txt', canRemove: true }), file({ id: 'a4', name: 'other.txt' })] })]),
  })

  const section = await attachments()
  expect(await within(section).findByRole('button', { name: 'Quitar door.png' })).toBeInTheDocument()
  expect(within(section).queryByRole('button', { name: 'Quitar theirs.png' })).not.toBeInTheDocument()
  expect(await screen.findByRole('button', { name: 'Quitar mine.txt' })).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Quitar other.txt' })).not.toBeInTheDocument()
})

test('a document that takes no attachments has no section for them nor a way to attach, and never asks for them', async () => {
  const fetchMock = open({}, { ...order, attachments: false })

  expect(await box()).toBeInTheDocument()
  expect(screen.queryByRole('region', { name: 'Adjuntos' })).not.toBeInTheDocument()
  expect(screen.queryByLabelText('Adjuntar')).not.toBeInTheDocument()
  expect(calls(fetchMock, 'GET', `${BASE}/attachments`)).toHaveLength(0)
})

test('a document that takes attachments and no comments has its section and no box to comment', async () => {
  const fetchMock = open({ [FILES]: ok([file()]) }, { ...order, comments: false })

  const section = await attachments()
  expect(await within(section).findByRole('link', { name: 'Descargar door.png' })).toBeInTheDocument()
  expect(within(section).getByLabelText('Adjuntar')).toBeInTheDocument()
  expect(screen.queryByRole('textbox', { name: 'Comentario' })).not.toBeInTheDocument()
  expect(screen.queryByRole('region', { name: 'Conversación' })).not.toBeInTheDocument()
  expect(calls(fetchMock, 'GET', `${BASE}/comments`)).toHaveLength(0)
})
