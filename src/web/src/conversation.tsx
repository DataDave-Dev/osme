// SPDX-License-Identifier: LGPL-3.0-or-later
import { Download, Paperclip, X } from 'lucide-react'
import { type FormEvent, type RefObject, useEffect, useId, useRef, useState } from 'react'
import { api, ApiFailure, type Attachment, type DocumentDescription, TIMED_OUT } from './api'
import { FieldLabel } from './forms'
import { type MessageKey, nameOf, type Reason, t, wordsOf } from './messages'
import { formatDateTime, formatSize } from './records'
import { Loaded } from './screens'
import { useLoad } from './useLoad'

// Commenting and attaching from the detail of a record of any document that takes it
// (specs/pantallas-genericas; change 0-3-3, decisions 20, 23 and 24).

/** The largest file the server takes (change 0-3-3, decision 3): one over it is not sent to be refused. */
const MAX_FILE_BYTES = 10 * 1024 * 1024

/** Says what was done, by its key and the name of the file when it is about one. */
export type Tell = (said: MessageKey, name?: string) => void

/** Whose files are drawn, and what to do once one of them changed: say it and ask for everything again. */
export interface FilesOf {
  documentKey: string
  recordId: string
  onChange: Tell
}

/**
 * Why the server did not take a comment or a file. A record full of files and a comment
 * with too many are refused with the same code: where it happened says which one it was.
 */
function reasonOf(error: unknown, where: 'record' | 'comment', otherwise: MessageKey): Reason {
  const failure = error instanceof ApiFailure ? error : null
  if (failure?.code === 'validation' && failure.fields[0]) return failure.fields[0]
  switch (failure?.code) {
    case 'file_too_large':
    case 'body_too_large':
      return 'error.file_too_large'
    case 'too_many_attachments':
      return `error.too_many_attachments.${where}`
    case 'final':
      return 'finalState'
    case 'forbidden':
      return 'forbidden'
    case TIMED_OUT:
      return 'saveTimedOut'
    default:
      return otherwise
  }
}

/** For a removal: a file the server no longer has was removed, which is all that was wanted. */
function orGone(error: unknown) {
  if (!(error instanceof ApiFailure && error.code === 'not_found')) throw error
}

/**
 * The files of a record or of a comment: the name of each downloads it, always as a file to save.
 * Removing is offered only where the server says the account may. Of a removed one, only that it
 * was, who did it and when.
 */
export function Files({ files, documentKey, recordId, onChange }: FilesOf & { files: Attachment[] }) {
  const [failed, setFailed] = useState<{ id: string; reason: Reason }>()
  const [removing, setRemoving] = useState(false)
  // The button that had the cursor goes away with the file: the cursor is left on the line that takes its place.
  const removed = useRef<string>(undefined)
  const rows = useRef(new Map<string, HTMLLIElement>())
  useEffect(() => {
    const id = removed.current
    // Whatever arrived, the wait for it ends here: a later list never takes the cursor back there.
    removed.current = undefined
    if (id !== undefined && files.some((file) => file.id === id && file.isRemoved)) rows.current.get(id)?.focus()
  }, [files])

  async function remove(file: Attachment) {
    if (removing) return
    setRemoving(true)
    setFailed(undefined)
    try {
      // Already gone for the server (asked twice while the list travelled): that is what was asked for.
      await api.detach(documentKey, recordId, file.id).catch(orGone)
      removed.current = file.id
      onChange('attachmentRemovedSaid')
    } catch (error) {
      setFailed({ id: file.id, reason: reasonOf(error, 'record', 'removeFailed') })
    } finally {
      setRemoving(false)
    }
  }

  return (
    <ul className="files">
      {files.map((file) =>
        file.isRemoved || file.name === null ? (
          <li
            key={file.id}
            className="removed"
            tabIndex={-1}
            ref={(row) => {
              if (row) rows.current.set(file.id, row)
              else rows.current.delete(file.id)
            }}
          >
            <span>{t('attachmentRemoved')}</span>
            <span className="file-meta">
              {nameOf({ name: file.removedBy })}
              {file.removedAt && <time dateTime={file.removedAt}>{formatDateTime(file.removedAt)}</time>}
            </span>
          </li>
        ) : (
          <li key={file.id}>
            <a href={api.attachmentUrl(documentKey, recordId, file.id)} download={file.name} aria-label={t('downloadOf', { name: file.name })}>
              <Download aria-hidden="true" size={15} />
              {file.name}
            </a>
            <span className="file-meta">
              <span>{formatSize(file.size)}</span>
              {nameOf({ name: file.by })}
              <time dateTime={file.createdAt}>{formatDateTime(file.createdAt)}</time>
            </span>
            {file.canRemove && (
              <button type="button" className="plain" aria-disabled={removing || undefined} aria-label={t('removeOf', { name: file.name })} onClick={() => void remove(file)}>
                <X aria-hidden="true" size={15} />
                {t('remove')}
              </button>
            )}
            {failed?.id === file.id && (
              <p role="alert" className="field-error">
                {wordsOf(failed.reason)}
              </p>
            )}
          </li>
        ),
      )}
    </ul>
  )
}

interface PickerProps {
  documentKey: string
  recordId: string
  /** Left waiting for the comment being written, instead of added to the record. */
  waiting: boolean
  onAttached: (file: Attachment) => void
  /** Told when a file starts going up (1) and when it stops (-1), for whoever must wait for them. */
  onTravel?: (by: 1 | -1) => void
  /** The control that chooses files, for whoever must leave the cursor on it. */
  control?: RefObject<HTMLInputElement | null>
}

/** A file on its way up, or one the server did not take and why. */
interface Upload {
  key: number
  name: string
  reason?: Reason
}

/**
 * "Adjuntar": each file chosen goes up by itself, at once. While it travels the screen says so;
 * one the server refuses stays named with the reason, and the rest are not lost with it.
 */
function Picker({ documentKey, recordId, waiting, onAttached, onTravel, control }: PickerProps) {
  const [uploads, setUploads] = useState<Upload[]>([])
  const next = useRef(0)

  async function send(file: File) {
    const key = next.current++
    // The server would refuse it after receiving it all, and a browser may not get to read why.
    if (file.size > MAX_FILE_BYTES) {
      setUploads((current) => [...current, { key, name: file.name, reason: 'error.file_too_large' }])
      return
    }
    setUploads((current) => [...current, { key, name: file.name }])
    onTravel?.(1)
    try {
      const attached = await api.attach(documentKey, recordId, file, waiting)
      setUploads((current) => current.filter((upload) => upload.key !== key))
      onAttached(attached)
    } catch (error) {
      const reason = reasonOf(error, 'record', 'attachFailed')
      setUploads((current) => current.map((upload) => (upload.key === key ? { ...upload, reason } : upload)))
    } finally {
      onTravel?.(-1)
    }
  }

  return (
    <div className="picker">
      {uploads.length > 0 && (
        <ul className="files">
          {uploads.map((upload) =>
            upload.reason ? (
              // The role goes inside: on the item itself it would stop being an item of the list.
              <li key={upload.key} className="refused">
                <span role="alert">
                  <span>{upload.name}</span>
                  <span className="field-error">{wordsOf(upload.reason)}</span>
                </span>
              </li>
            ) : (
              <li key={upload.key}>
                <span role="status">{t('uploading', { name: upload.name })}</span>
              </li>
            ),
          )}
        </ul>
      )}
      {/* The control of the browser, out of sight: the label is the button, and takes the cursor with it. */}
      <label className="button attach">
        <Paperclip aria-hidden="true" size={16} />
        {t('attach')}
        <input
          type="file"
          multiple
          ref={control}
          className="visually-hidden"
          onChange={(event) => {
            // What was refused before is not asked about again: a new choice starts clean.
            setUploads((current) => current.filter((upload) => !upload.reason))
            for (const file of event.target.files ?? []) void send(file)
            // The same file can be chosen again after a rejection.
            event.target.value = ''
          }}
        />
      </label>
    </div>
  )
}

interface AttachmentsProps extends FilesOf {
  canAdd: boolean
  /** Every change accepted asks for the files again. */
  moves: number
}

/** The files of the record itself, under its data; the ones of a comment go inside the comment. */
export function Attachments({ documentKey, recordId, canAdd, moves, onChange }: AttachmentsProps) {
  const load = useLoad(
    `${documentKey}/${recordId}/attachments/${moves}`,
    () => api.attachments(documentKey, recordId),
    `${documentKey}/${recordId}/attachments`,
  )
  return (
    <section className="panel" aria-label={t('attachments')}>
      <h2>{t('attachments')}</h2>
      <div className="panel-body attachments">
        <Loaded load={load}>
          {(files) =>
            files.length === 0 ? (
              <p className="hint">{t('noAttachments')}</p>
            ) : (
              <Files files={files} documentKey={documentKey} recordId={recordId} onChange={onChange} />
            )
          }
        </Loaded>
        {canAdd && (
          <Picker
            documentKey={documentKey}
            recordId={recordId}
            waiting={false}
            onAttached={(file) => onChange('attached', file.name ?? '')}
          />
        )}
      </div>
    </section>
  )
}

interface CommentBoxProps {
  document: DocumentDescription
  recordId: string
  onChange: Tell
  /** Whoever sees every record of the document may leave a note the rest never see. */
  seesAll: boolean
}

/** Where a comment is written, above the timeline: its text, its files and, for whoever may, the internal note. */
export function CommentBox({ document, recordId, seesAll, onChange }: CommentBoxProps) {
  const [text, setText] = useState('')
  const [isInternal, setIsInternal] = useState(false)
  const [files, setFiles] = useState<Attachment[]>([])
  const [problem, setProblem] = useState<Reason>()
  const [sending, setSending] = useState(false)
  const [discarding, setDiscarding] = useState(false)
  // Said apart from what is wrong with the text: nothing is, the files are just not all here yet.
  const [mustWait, setMustWait] = useState(false)
  // What already travelled with a comment or was discarded: the list of what waits may arrive late and bring it back.
  const published = useRef(new Set<string>())
  // Said apart too: a file that could not be discarded says nothing of the text.
  const [discardFailed, setDiscardFailed] = useState<Reason>()
  // State updates wait for a render; the ref closes the door within the same tick.
  const busy = useRef(false)
  const area = useRef<HTMLTextAreaElement>(null)
  const travelling = useRef(0)
  const chooser = useRef<HTMLInputElement>(null)
  const id = useId()

  // What this account left waiting here before, in another visit or before reloading: it still
  // counts for the record, so it is shown to be sent or discarded.
  useEffect(() => {
    if (!document.attachments) return
    let current = true
    api.waitingAttachments(document.key, recordId).then(
      (waiting) =>
        current &&
        setFiles((chosen) => [
          ...waiting.filter((file) => !published.current.has(file.id) && !chosen.some((kept) => kept.id === file.id)),
          ...chosen,
        ]),
      // Not knowing of them takes nothing away: they are not shown, and expire by themselves.
      () => undefined,
    )
    return () => {
      current = false
    }
  }, [document.key, document.attachments, recordId])

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (busy.current) return
    // A file still going up would be left out of the comment it was chosen for.
    if (travelling.current > 0) {
      setMustWait(true)
      return
    }
    if (text.trim() === '' && files.length === 0) {
      setProblem('error.empty_comment')
      area.current?.focus()
      return
    }
    busy.current = true
    setSending(true)
    setProblem(undefined)
    setDiscardFailed(undefined)
    const sent = files.map((file) => file.id)
    try {
      await api.comment(document.key, recordId, { body: text, internal: isInternal, attachments: sent })
      for (const id of sent) published.current.add(id)
      setText('')
      setIsInternal(false)
      // Only what travelled with it: a file that arrived meanwhile stays for the next comment.
      setFiles((current) => current.filter((file) => !sent.includes(file.id)))
      onChange('commentPublished')
    } catch (error) {
      setProblem(reasonOf(error, 'comment', 'commentFailed'))
    } finally {
      busy.current = false
      setSending(false)
    }
  }

  /** A file chosen and not wanted after all: it is taken off the server, where it was waiting. */
  async function discard(file: Attachment) {
    if (busy.current) return
    busy.current = true
    setDiscarding(true)
    setDiscardFailed(undefined)
    try {
      // Already gone, expired or discarded before: that is what was asked for.
      await api.detach(document.key, recordId, file.id).catch(orGone)
      published.current.add(file.id)
      setFiles((current) => current.filter((kept) => kept.id !== file.id))
      // Its line goes away with it: the cursor is left on the way to choose another.
      chooser.current?.focus()
    } catch (error) {
      setDiscardFailed(reasonOf(error, 'comment', 'removeFailed'))
    } finally {
      busy.current = false
      setDiscarding(false)
    }
  }

  return (
    <form onSubmit={submit} noValidate className="comment-box">
      <div className="field">
        <FieldLabel htmlFor={id}>{t('commentBody')}</FieldLabel>
        <textarea
          id={id}
          ref={area}
          rows={3}
          value={text}
          aria-invalid={problem ? true : undefined}
          aria-describedby={problem ? `${id}-error` : undefined}
          onChange={(event) => {
            setText(event.target.value)
            setProblem(undefined)
          }}
        />
        {problem && (
          <p className="field-error" id={`${id}-error`} role="alert">
            {wordsOf(problem)}
          </p>
        )}
      </div>
      {files.length > 0 && (
        <ul className="files">
          {files.map((file) => (
            <li key={file.id}>
              <span>{file.name}</span>
              <span className="file-meta">
                <span>{formatSize(file.size)}</span>
              </span>
              <button
                type="button"
                className="plain"
                aria-disabled={sending || discarding || undefined}
                aria-label={t('removeOf', { name: file.name ?? '' })}
                onClick={() => void discard(file)}
              >
                <X aria-hidden="true" size={15} />
                {t('remove')}
              </button>
            </li>
          ))}
        </ul>
      )}
      {(mustWait || discardFailed) && (
        <p className="field-error" role="alert">
          {wordsOf(mustWait ? 'error.uploads_running' : discardFailed!)}
        </p>
      )}
      <div className="comment-actions">
        {document.attachments && (
          <Picker
            documentKey={document.key}
            recordId={recordId}
            waiting
            onTravel={(by) => {
              travelling.current += by
              // The last one arrived: there is nothing left to wait for.
              if (travelling.current === 0) setMustWait(false)
            }}
            control={chooser}
            onAttached={(file) => setFiles((current) => [...current, file])}
          />
        )}
        {seesAll && (
          <label className="choice">
            <input type="checkbox" checked={isInternal} onChange={(event) => setIsInternal(event.target.checked)} />
            {t('internalNote')}
          </label>
        )}
        <button type="submit" className="primary" aria-disabled={sending || discarding || undefined}>
          {t(sending ? 'commenting' : 'comment')}
        </button>
      </div>
    </form>
  )
}
