// SPDX-License-Identifier: LGPL-3.0-or-later
import { ArrowLeft, Pencil } from 'lucide-react'
import { type FormEvent, useEffect, useRef, useState } from 'react'
import {
  api, ApiFailure, type AccountReference, type CatalogAction, type DocumentDescription, type DocumentRecord, type FieldDescription,
  type FieldError, notSaved, type TransitionDescription,
} from './api'
import { Activity } from './activity'
import { CatalogActions, CatalogField, CatalogMarks } from './catalog'
import { Attachments, CommentBox, type Tell } from './conversation'
import { FieldInput, FieldValue } from './fields'
import { FieldLabel } from './forms'
import { describeError, type MessageKey, nameOf, type Said, t } from './messages'
import { editPath, listPath } from './paths'
import { focusField, hasControl, holdBack, isBlank, standing, standingProblem } from './required'
import { catalogProblemOf, isFinal, statusOf, textOf } from './records'
import { Loaded } from './screens'
import { useAccount } from './session'
import { ScreenHeader } from './shell'
import { DocumentIcon, Notice } from './ui'
import { useLoad, useLoaded } from './useLoad'

/**
 * A record in its own screen: its data, its state and what can be done with it. Everything comes
 * from the description of the document; there is no code here for any document in particular.
 */
export function RecordScreen({ documentKey, id }: { documentKey: string; id: string }) {
  const load = useLoad(`${documentKey}/${id}`, () => Promise.all([api.describe(documentKey), api.get(documentKey, id)]))
  return <Loaded load={load}>{([document, record]) => <Detail document={document} stored={record} onReload={load.retry} />}</Loaded>
}

/** What the detail is asking for before sending: the fields a state requires, or whom to assign to. */
type Asking = (
  | { kind: 'transition'; transition: TransitionDescription; fields: FieldDescription[] }
  | { kind: 'assign'; field: FieldDescription }
) & {
  /** The one the person was looking at when they began: the answer goes with it, whatever was loaded since. */
  version: number
}

/** What is being asked for as the description at hand says it: another language brings another description. */
function inWordsOf(document: DocumentDescription, asking: Asking): Asking {
  const now = (field: FieldDescription) => document.fields.find((known) => known.name === field.name) ?? field
  if (asking.kind === 'assign') return { ...asking, field: now(asking.field) }
  const { from, to } = asking.transition
  const transition = document.transitions?.find((known) => known.from === from && known.to === to) ?? asking.transition
  return { ...asking, transition, fields: asking.fields.map(now) }
}

/** Why an action did not go through: somebody else changed the record, it takes no change, or the reasons there were. */
type Problem = { kind: 'conflict' | 'final' } | { kind: 'failed'; reason: MessageKey } | { kind: 'rejected'; errors: FieldError[] }

/** What went through: the fields that changed, or a sentence, about a file or about the value itself. */
type Told = { changed: string[] } | { key: MessageKey; name?: string }

/** How many movements the server delivers at most: with that many, there are older ones in the change log. */
const HISTORY_LIMIT = 200

/** How many comments the server delivers at most; it says itself when there are more. */
const COMMENTS_LIMIT = 200

function Detail({ document, stored, onReload }: { document: DocumentDescription; stored: DocumentRecord; onReload: () => void }) {
  const account = useAccount()
  const me = account.account.id
  const [record, setRecord] = useLoaded(stored)
  const [asked, setAsking] = useState<Asking | null>(null)
  const asking = asked && inWordsOf(document, asked)
  const [problem, setProblem] = useState<Problem | null>(null)
  const [sending, setSending] = useState(false)
  // Every change accepted is one more movement: the history is asked for again.
  const [moves, setMoves] = useState(0)
  // What a screen reader is told went through: the buttons that did it are no longer there to say so.
  const [said, setSaid] = useState<Told | null>(null)
  // An action that ends, done or cancelled, takes its controls with it: the cursor goes back to the title.
  const title = useRef<HTMLHeadingElement>(null)
  const [ended, setEnded] = useState(0)
  useEffect(() => {
    if (ended > 0) title.current?.focus()
  }, [ended])

  const status = statusOf(document, record)
  // Nothing is offered to whoever cannot change the document, nor on a record that takes no change.
  const canAct = document.canUpdate === true && !isFinal(document, record)
  // Commenting and attaching have their own permission, and stop too where the record takes no change.
  const canTalk = document.canComment === true && !isFinal(document, record)
  // Internal notes are of whoever sees every record of the document, not only its own.
  const seesAll = account.permissions.some((permission) => permission.key === `${document.key}.read` && permission.scope === 'all')
  /** A comment or a file went through: it is said, and the files and the timeline are asked for again. */
  const talked: Tell = (key, name) => {
    setSaid({ key, name })
    setMoves((n) => n + 1)
  }
  const transitions = canAct ? (document.transitions ?? []).filter((transition) => transition.from === status) : []
  const accountFields = canAct ? document.fields.filter((field) => field.type === 'account') : []

  /** Sends a change with the version read. What the server rejects of a field comes back; the rest is said on the screen. */
  async function change(changes: Record<string, string | null>, version: number): Promise<FieldError[]> {
    if (sending) return []
    setSending(true)
    setProblem(null)
    try {
      const saved = await api.update(document.key, record.id, changes, version)
      setRecord(saved)
      setAsking(null)
      setMoves((n) => n + 1)
      setSaid({ changed: Object.keys(changes) })
      setEnded((n) => n + 1)
      return []
    } catch (error) {
      const failure = error instanceof ApiFailure ? error : null
      if (failure?.code === 'validation' && failure.fields.length > 0) return failure.fields
      setProblem(failure?.code === 'conflict' || failure?.code === 'final' ? { kind: failure.code } : { kind: 'failed', reason: notSaved(error) })
      return []
    } finally {
      setSending(false)
    }
  }

  /** Turns a value of a catalog off or on, or makes it the default, with the version read. */
  async function act(action: CatalogAction, done: MessageKey) {
    if (sending) return
    setSending(true)
    setProblem(null)
    try {
      setRecord(await api.catalogAct(document.key, record.id, action, record.version))
      setMoves((n) => n + 1)
      setSaid({ key: done })
      // The button that did it is gone: the cursor goes back to the title.
      setEnded((n) => n + 1)
    } catch (error) {
      setProblem(catalogProblemOf(error))
    } finally {
      setSending(false)
    }
  }

  /** A state that requires a field still empty asks for it first; any other transition goes straight. */
  function move(transition: TransitionDescription) {
    if (sending) return
    const missing = document.fields.filter(
      (field) => field.requiredIn?.includes(transition.to) && isBlank(record[field.name]) && hasControl({ ...field, readOnly: false }),
    )
    if (missing.length > 0) setAsking({ kind: 'transition', transition, fields: missing, version: record.version })
    else void direct({ status: transition.to })
  }

  /** A change sent with nothing asked first: there is no field to say a rejection under, so the screen says why. */
  async function direct(changes: Record<string, string | null>) {
    const rejected = await change(changes, record.version)
    if (rejected.length > 0) setProblem({ kind: 'rejected', errors: rejected })
  }

  const cancel = () => {
    setAsking(null)
    setEnded((n) => n + 1)
  }

  const assigned = (field: FieldDescription) => (record[field.name] as AccountReference | null)?.id

  return (
    <>
      <ScreenHeader icon={<DocumentIcon name={document.icon} size={22} />} title={document.label} titleRef={title}>
        <a className="button" href={listPath(document.key)}>
          <ArrowLeft aria-hidden="true" size={17} />
          {t('backToList')}
        </a>
        {canAct && (
          <a className="button" href={editPath(document.key, record.id)}>
            <Pencil aria-hidden="true" size={16} />
            {t('edit')}
          </a>
        )}
        {/* While something is being asked for, the actions wait: one thing at a time. */}
        {!asking && document.catalog && canAct && <CatalogActions document={document} value={record} disabled={sending} onAct={(action, done) => void act(action, done)} />}
        {!asking &&
          accountFields.map((field) => (
            <span key={field.name} className="action-group">
              <button type="button" disabled={sending} onClick={() => setAsking({ kind: 'assign', field, version: record.version })}>
                {accountFields.length > 1 ? `${t('assign')}: ${field.label}` : t('assign')}
              </button>
              {assigned(field) !== me && (
                <button type="button" aria-disabled={sending || undefined} onClick={() => void direct({ [field.name]: me })}>
                  {accountFields.length > 1 ? `${t('take')}: ${field.label}` : t('take')}
                </button>
              )}
            </span>
          ))}
        {/* The first transition declared from this state is the main action, and goes last. */}
        {!asking &&
          [...transitions].reverse().map((transition, index, all) => (
            <button
              key={transition.to}
              type="button"
              className={index === all.length - 1 ? 'primary' : undefined}
              aria-disabled={sending || undefined}
              onClick={() => move(transition)}
            >
              {transition.label}
            </button>
          ))}
      </ScreenHeader>

      {/* The region stays and what it says is new each time: the same words twice in a row are said twice. */}
      <p role="status" className="visually-hidden">
        {said && <span key={moves}>{toldOf(document, record, said)}</span>}
      </p>

      {problem && (
        <Notice tone={problem.kind === 'failed' || problem.kind === 'rejected' ? 'danger' : 'warning'} role="alert">
          <p>{problemOf(document, problem)}</p>
          {(problem.kind === 'conflict' || problem.kind === 'final') && (
            <button type="button" onClick={onReload}>
              {t('reload')}
            </button>
          )}
        </Notice>
      )}

      {asking?.kind === 'transition' && (
        <TransitionForm
          key={asking.transition.to}
          asking={asking}
          record={record}
          sending={sending}
          onSend={(values) => change({ status: asking.transition.to, ...values }, asking.version)}
          onCancel={cancel}
        />
      )}
      {asking?.kind === 'assign' && (
        <AssignForm
          key={asking.field.name}
          documentKey={document.key}
          field={asking.field}
          current={assigned(asking.field) ?? ''}
          sending={sending}
          onSend={(account) => change({ [asking.field.name]: account || null }, asking.version)}
          onCancel={cancel}
        />
      )}

      {document.catalog && (
        <p className="catalog-marks">
          <CatalogMarks value={record} />
          {/* Why the default offers no way to be turned off. */}
          {canAct && record.is_default === true && <span className="hint">{t('refusal.is_default')}</span>}
        </p>
      )}

      <dl className="record panel">
        {document.fields.map((field) => (
          <div key={field.name}>
            <dt>{field.label}</dt>
            <dd className={field.type === 'long_text' ? 'long-text' : undefined}>
              {document.catalog ? <CatalogField document={document} field={field} value={record} /> : <FieldValue field={field} value={record[field.name]} />}
            </dd>
          </div>
        ))}
      </dl>

      {document.attachments && (
        <Attachments documentKey={document.key} recordId={record.id} canAdd={canTalk} moves={moves} onChange={talked} />
      )}

      {/* Without the permission to read the history, the timeline holds only the comments; with neither, there is none. */}
      {(document.canReadHistory || document.comments) && (
        <History document={document} id={record.id} moves={moves} onChange={talked}>
          {document.comments && canTalk && (
            <CommentBox document={document} recordId={record.id} seesAll={seesAll} onChange={talked} />
          )}
        </History>
      )}
    </>
  )
}

/** Why an action did not go through, in words. */
function problemOf(document: DocumentDescription, problem: Problem): string {
  if (problem.kind === 'failed') return t(problem.reason)
  if (problem.kind !== 'rejected') return t(problem.kind === 'conflict' ? 'changedElsewhere' : 'finalState')
  return problem.errors.map((error) => {
    const field = document.fields.find((known) => known.name === error.field)
    const reason = describeError(error, field)
    return field ? t('errorOfField', { label: field.label, reason }) : reason
  }).join(' ')
}

/** What went through, in words: what is about no file is about the record, by the name it has. */
const toldOf = (document: DocumentDescription, record: DocumentRecord, said: Told): string =>
  'changed' in said
    ? said.changed.map((name) => shownChange(document, record, name)).join('. ')
    : t(said.key, { name: said.name ?? String(record.name ?? '') })

/** A field of the record as it was left, in words: its label and what it holds now. */
function shownChange(document: DocumentDescription, record: DocumentRecord, name: string): string {
  const field = document.fields.find((known) => known.name === name)
  if (!field) return ''
  const value = record[name]
  const text =
    value === null || value === undefined || value === ''
      ? t('nothing')
      : typeof value === 'object'
        ? nameOf(value)
        : (field.options?.find((option) => option.value === value)?.label ?? String(value))
  return t('changeOf', { label: field.label, value: text })
}

interface TransitionFormProps {
  asking: Extract<Asking, { kind: 'transition' }>
  record: DocumentRecord
  sending: boolean
  onSend: (values: Record<string, string>) => Promise<FieldError[]>
  onCancel: () => void
}

/** The fields a state requires, asked for before the transition is sent. Empty, it does not move. */
function TransitionForm({ asking, record, sending, onSend, onCancel }: TransitionFormProps) {
  const fields = asking.fields.map((field) => ({ ...field, required: true, readOnly: false }))
  const [values, setValues] = useState<Record<string, string>>(() => Object.fromEntries(fields.map((field) => [field.name, textOf(record, field.name)])))
  const [errors, setErrors] = useState<FieldError[]>([])
  const [problem, setProblem] = useState<Said>('')
  const form = useRef<HTMLFormElement>(null)
  // What is asked for takes the cursor: the button that asked is no longer on the screen.
  useEffect(() => {
    form.current?.querySelector<HTMLElement>('input, textarea, select')?.focus()
  }, [])

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (sending) return
    if (holdBack(form.current, fields.map((field) => field.name), values, { setErrors, setProblem })) return
    setErrors([])
    setProblem('')
    const rejected = await onSend(values)
    if (rejected.length === 0) return
    setErrors(rejected)
    setProblem('saveRejected')
    const first = rejected.find((error) => fields.some((field) => field.name === error.field))
    if (first) focusField(form.current, first.field)
  }

  const orphans = errors.filter((error) => fields.every((field) => field.name !== error.field))
  const said = standingProblem(problem, errors, values)

  return (
    <form ref={form} onSubmit={submit} noValidate className="form boxed">
      {said && (
        <Notice tone="danger" role="alert" className="form-problem">
          <p>{t(said)}</p>
          {orphans.map((error) => (
            <p key={error.field}>{describeError(error)}</p>
          ))}
        </Notice>
      )}
      {fields.map((field) => {
        const error = standing(errors, values[field.name] ?? '').find((e) => e.field === field.name)
        return (
          <FieldInput
            key={field.name}
            field={field}
            value={values[field.name] ?? ''}
            error={error && describeError(error, field)}
            onChange={(value) => setValues((current) => ({ ...current, [field.name]: value }))}
          />
        )
      })}
      <div className="form-actions">
        <button type="submit" className="primary" aria-disabled={sending || undefined}>
          {asking.transition.label}
        </button>
        <button type="button" onClick={onCancel}>
          {t('cancel')}
        </button>
      </div>
    </form>
  )
}

interface AssignFormProps {
  documentKey: string
  field: FieldDescription
  current: string
  sending: boolean
  onSend: (account: string) => Promise<FieldError[]>
  onCancel: () => void
}

/** Whom the record is left with: one of the accounts the field accepts, or nobody when it may stay empty. */
function AssignForm({ documentKey, field, current, sending, onSend, onCancel }: AssignFormProps) {
  const load = useLoad(`${documentKey}/${field.name}/accounts`, () => api.fieldAccounts(documentKey, field.name))
  const [chosen, setChosen] = useState(current)
  const [rejected, setRejected] = useState<FieldError[]>([])
  const id = `assign-${field.name}`

  return (
    <Loaded load={load}>
      {(accounts) => {
        // What is shown is what is sent: whoever had the record may no longer be one of the accounts.
        const shown = accounts.some((account) => account.id === chosen) ? chosen : field.required ? (accounts[0]?.id ?? '') : ''
        return (
        <form
          className="form boxed"
          noValidate
          onSubmit={(event) => {
            event.preventDefault()
            void onSend(shown).then(setRejected)
          }}
        >
          <div className="field">
            <FieldLabel htmlFor={id} required={field.required}>
              {field.label}
            </FieldLabel>
            <select
              id={id}
              name={field.name}
              value={shown}
              // What is asked for takes the cursor: the button that asked is no longer on the screen.
              autoFocus
              aria-invalid={rejected.length > 0 ? true : undefined}
              aria-describedby={rejected.length > 0 ? `${id}-error` : undefined}
              onChange={(event) => {
                setChosen(event.target.value)
                setRejected([])
              }}
            >
              {!field.required && <option value="">{t('unassigned')}</option>}
              {accounts.map((account) => (
                <option key={account.id} value={account.id}>
                  {nameOf(account)}
                </option>
              ))}
            </select>
            {rejected.length > 0 && (
              <p className="field-error" id={`${id}-error`}>
                {describeError(rejected[0]!)}
              </p>
            )}
          </div>
          <div className="form-actions">
            <button type="submit" className="primary" aria-disabled={sending || undefined}>
              {t('assign')}
            </button>
            <button type="button" onClick={onCancel}>
              {t('cancel')}
            </button>
          </div>
        </form>
        )
      }}
    </Loaded>
  )
}

interface HistoryProps {
  document: DocumentDescription
  id: string
  moves: number
  onChange: Tell
  /** The box to comment, above the timeline: the newest goes on top. */
  children?: React.ReactNode
}

/**
 * What happened to the record as one timeline: its history, for whoever may read it, and its
 * comments, where the document takes them. Only what the account may see is ever asked for.
 */
function History({ document, id, moves, onChange, children }: HistoryProps) {
  const load = useLoad(
    `${document.key}/${id}/history/${moves}`,
    () =>
      Promise.all([
        document.canReadHistory ? api.history(document.key, id) : [],
        document.comments ? api.comments(document.key, id) : { items: [], hasMore: false },
      ]),
    `${document.key}/${id}/history`,
  )
  const title = t(document.comments ? 'conversation' : 'history')
  return (
    <section className="panel" aria-label={title}>
      <h2>{title}</h2>
      {children}
      <Loaded load={load}>
        {([entries, comments]) => (
          <>
            <Activity entries={entries} comments={comments.items} files={{ documentKey: document.key, recordId: id, onChange }} />
            {comments.hasMore && <p className="hint activity-limit">{t('commentsLimit', { n: COMMENTS_LIMIT })}</p>}
            {entries.length >= HISTORY_LIMIT && <p className="hint activity-limit">{t('historyLimit', { n: HISTORY_LIMIT })}</p>}
          </>
        )}
      </Loaded>
    </section>
  )
}
