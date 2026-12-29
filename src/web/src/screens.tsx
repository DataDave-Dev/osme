// SPDX-License-Identifier: LGPL-3.0-or-later
import { Plus } from 'lucide-react'
import { type FormEvent, useRef, useState } from 'react'
import { api, ApiFailure, type DocumentDescription, type DocumentRecord, type FieldError, notSaved, type ValueReference } from './api'
import { CatalogTable } from './catalog'
import { FieldInput, FieldValue } from './fields'
import { Loading } from './loading'
import { describeError, type Said, t } from './messages'
import { listPath, newPath, recordPath } from './paths'
import { isFinal, statusOf, textOf } from './records'
import { focusField, hasControl, holdBack, isBlank, standing, standingProblem } from './required'
import { ScreenHeader } from './shell'
import { DocumentIcon, EmptyState, Notice, ScreenMessage } from './ui'
import { type Load, useLoad } from './useLoad'

/** Loading and failure look the same on every screen; only the ready state differs. */
export function Loaded<T>({ load, children }: { load: { state: Load<T>; retry: () => void }; children: (data: T) => React.ReactNode }) {
  const { state, retry } = load
  if (state.status === 'loading') return <Loading />
  if (state.status === 'ready') return children(state.data)
  if (state.error instanceof ApiFailure && state.error.code === 'not_found') return <ScreenMessage tone="warning" role="alert"><p>{t('notFound')}</p></ScreenMessage>
  if (state.error instanceof ApiFailure && state.error.code === 'forbidden') return <ScreenMessage tone="warning" role="alert"><p>{t('forbidden')}</p></ScreenMessage>
  return (
    <ScreenMessage tone="danger" role="alert">
      <p>{t('loadFailed')}</p>
      <button type="button" onClick={retry}>
        {t('retry')}
      </button>
    </ScreenMessage>
  )
}

/** How many records the server delivers at most, except of a catalog: with that many, there may be older ones. */
const LIST_LIMIT = 100

interface DocumentScreenProps {
  documentKey: string
}

/** The records of a document. Creating and opening lead to other screens: the list never edits. */
export function ListScreen({ documentKey, canCreate = true }: DocumentScreenProps & { canCreate?: boolean }) {
  const load = useLoad(documentKey, () => Promise.all([api.describe(documentKey), api.list(documentKey)]))

  return (
    <Loaded load={load}>
      {([document, records]) => {
        const columns = document.fields.filter((field) => field.inList)
        return (
          <>
            <ScreenHeader
              icon={<DocumentIcon name={document.icon} size={22} />}
              title={document.pluralLabel ?? document.label}
              lead={document.description ?? undefined}
            >
              {canCreate && records.length > 0 && (
                <a className="button primary" href={newPath(documentKey)}>
                  <Plus aria-hidden="true" size={17} />
                  {t('create')}
                </a>
              )}
            </ScreenHeader>
            {records.length === 0 ? (
              <EmptyState icon={<DocumentIcon name={document.icon} size={26} />} title={t('empty')}>
                {canCreate && (
                  <a className="button primary" href={newPath(documentKey)}>
                    <Plus aria-hidden="true" size={17} />
                    {t('createFirst')}
                  </a>
                )}
              </EmptyState>
            ) : document.catalog ? (
              <CatalogTable document={document} stored={records} onReload={load.retry} />
            ) : (
              <div className="panel table-scroll">
                <table>
                  <thead>
                    <tr>
                      {columns.map((field) => (
                        <th key={field.name} scope="col">
                          {field.label}
                        </th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {records.map((record) => (
                      <tr key={record.id}>
                        {columns.map((field, index) => (
                          <td key={field.name} data-label={index > 0 ? field.label : undefined}>
                            {index === 0 ? (
                              <a href={recordPath(documentKey, record.id)}>
                                <FieldValue field={field} value={record[field.name]} />
                              </a>
                            ) : (
                              <FieldValue field={field} value={record[field.name]} />
                            )}
                          </td>
                        ))}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
            {!document.catalog && records.length >= LIST_LIMIT && <p className="hint">{t('listLimit', { n: LIST_LIMIT })}</p>}
          </>
        )
      }}
    </Loaded>
  )
}

export function FormScreen({ documentKey, canCreate = true }: DocumentScreenProps & { canCreate?: boolean }) {
  const load = useLoad(documentKey, () => api.describe(documentKey))
  if (!canCreate) return <ScreenMessage tone="warning" role="alert"><p>{t('forbidden')}</p></ScreenMessage>
  return <Loaded load={load}>{(document) => <DocumentForm document={document} />}</Loaded>
}

/** The record of a document for its edit form: only who can change it, and not once it is in a final state. */
export function EditScreen({ documentKey, id }: DocumentScreenProps & { id: string }) {
  const load = useLoad(`${documentKey}/${id}/edit`, () => Promise.all([api.describe(documentKey), api.get(documentKey, id)]))
  return (
    <Loaded load={load}>
      {([document, record]) => {
        if (!document.canUpdate) return <ScreenMessage tone="warning" role="alert"><p>{t('forbidden')}</p></ScreenMessage>
        if (isFinal(document, record)) return <ScreenMessage tone="warning" role="alert"><p>{t('finalState')}</p></ScreenMessage>
        // A reload shows it loading: the form starts over with what is stored now. Another language does not.
        return <DocumentForm document={document} record={record} onReload={load.retry} />
      }}
    </Loaded>
  )
}

/** A required list offers no empty option, so the browser shows its first one: that is its value from the start. */
const shownAtFirst = (field: DocumentDescription['fields'][number]) =>
  field.type === 'option' && field.required ? (field.options?.[0]?.value ?? '') : ''

interface DocumentFormProps {
  document: DocumentDescription
  /** The record being edited; without one the form creates. */
  record?: DocumentRecord
  /** Asks for the record again, after somebody else changed it. */
  onReload?: () => void
}

/** What the server would store is the same: it trims, and blank is nothing. */
const sameText = (typed: string, stored: string) => typed.trim() === stored.trim() || (isBlank(typed) && isBlank(stored))

/**
 * The form of a document, to create a record or to edit one. The state and the accounts a field
 * points at have no control here: they change with the actions of the detail (change 0-3-1, decision 14).
 */
function DocumentForm({ document, record: latest, onReload }: DocumentFormProps) {
  // The one the person started from: against it is told what they changed and whether somebody else did too.
  const [record, setRecord] = useState(latest)
  const status = record ? statusOf(document, record) : null
  // Only what has a control can be asked for, and only there can a rejection be said under its field.
  // While the record is in a state that requires a field, the form asks for it like any required one.
  const fields = document.fields
    // A record is not born with everything: what is set later is not asked for, nor sent, when creating.
    .filter((field) => !field.readOnly && (record ? hasControl(field) : field.inCreate !== false))
    .map((field) => (status !== null && field.requiredIn?.includes(status) ? { ...field, required: true } : field))
  /** What a record points at through a field, when it points at a value of a catalog. */
  const pointed = (field: (typeof fields)[number]) => {
    if (field.type !== 'reference' || !record) return null
    const [was, now] = [record, latest].map((one) => (one?.[field.name] ?? null) as ValueReference | null)
    // The same value may come with its name in another language.
    return now?.id === was?.id ? now! : was!
  }
  const stored = (field: (typeof fields)[number]) =>
    field.type === 'reference' ? (pointed(field)?.id ?? '') : record ? textOf(record, field.name) : (field.default ?? shownAtFirst(field))
  const [values, setValues] = useState<Record<string, string>>(() => Object.fromEntries(fields.map((field) => [field.name, stored(field)])))
  // The same one, named in another language: what nobody touched follows it.
  if (record && latest && record !== latest && record.version === latest.version) {
    setRecord(latest)
    setValues(
      Object.fromEntries(
        fields.map((field) => [field.name, field.type !== 'reference' && values[field.name] === stored(field) ? textOf(latest, field.name) : (values[field.name] ?? '')]),
      ),
    )
  }
  const drawn = fields.filter(hasControl)
  const [errors, setErrors] = useState<FieldError[]>([])
  const [problem, setProblem] = useState<Said>('')
  const [isStale, setIsStale] = useState(false)
  const [saving, setSaving] = useState(false)
  // The reference fields whose values are still on their way: nothing is sent until they arrive or fail.
  const [loading, setLoading] = useState<Record<string, boolean>>({})
  const isLoading = Object.values(loading).some(Boolean)
  const [isWaited, setIsWaited] = useState(false)
  // State updates wait for a render; the ref closes the door within the same tick.
  const sending = useRef(false)
  const form = useRef<HTMLFormElement>(null)

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (sending.current) return
    // Values that could not be loaded: nothing is saved with that field blank, whether it is required or not.
    // What says why is beside the field, with its retry: the form adds no notice of its own.
    const retry = form.current?.querySelector<HTMLElement>('.values-failed button')
    if (retry) return retry.focus()
    // The button says it is busy while they are on their way, and whoever asks is told why nothing happens.
    if (isLoading) return setIsWaited(true)
    const required = drawn.filter((field) => field.required).map((field) => field.name)
    if (holdBack(form.current, required, values, { setErrors, setProblem })) return
    sending.current = true
    setSaving(true)
    setErrors([])
    setProblem('')
    try {
      if (record) {
        // Only what changed travels, with the version that was read.
        const changed = drawn.filter((field) => !sameText(values[field.name] ?? '', stored(field)))
        if (changed.length > 0)
          await api.update(document.key, record.id, Object.fromEntries(changed.map((field) => [field.name, values[field.name] ?? ''])), record.version)
        window.location.assign(recordPath(document.key, record.id))
      } else {
        const created = await api.create(document.key, values)
        window.location.assign(recordPath(document.key, created.id))
      }
    } catch (error) {
      const failure = error instanceof ApiFailure ? error : null
      const rejected = failure?.code === 'validation' ? failure.fields : []
      setErrors(rejected)
      // Somebody else changed it: nothing is saved nor thrown away until the person decides.
      setIsStale(failure?.code === 'conflict')
      setProblem(failure?.code === 'conflict' ? '' : failure?.code === 'final' ? 'finalState' : rejected.length > 0 ? 'saveRejected' : notSaved(error))
      sending.current = false
      setSaving(false)
      const first = rejected.find((e) => drawn.some((field) => field.name === e.field))
      if (first) focusField(form.current, first.field)
    }
  }

  const orphans = errors.filter((error) => drawn.every((field) => field.name !== error.field))
  const said = standingProblem(problem, errors, values)

  return (
    <>
      <ScreenHeader
        icon={<DocumentIcon name={document.icon} size={22} />}
        title={t(record ? 'editTitle' : 'newTitle', { label: document.label })}
      />
      <form ref={form} onSubmit={submit} noValidate className="form boxed">
        {isStale && (
          <Notice tone="warning" role="alert" className="form-problem">
            <p>{t('changedElsewhereTyping')}</p>
            <button type="button" onClick={onReload}>
              {t('reload')}
            </button>
          </Notice>
        )}
        {said && (
          <Notice tone="danger" role="alert" className="form-problem">
            <p>{t(said)}</p>
            {orphans.map((error) => {
              const field = fields.find((known) => known.name === error.field)
              const reason = describeError(error, field)
              return <p key={error.field}>{field ? t('errorOfField', { label: field.label, reason }) : reason}</p>
            })}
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
              documentKey={document.key}
              current={pointed(field)}
              onChange={(value) => setValues((current) => ({ ...current, [field.name]: value }))}
              onLoading={(isOn) => setLoading((before) => (before[field.name] === isOn ? before : { ...before, [field.name]: isOn }))}
            />
          )
        })}
        <p className="hint" role="status">
          {isLoading && isWaited ? t('valuesLoading') : ''}
        </p>
        <div className="form-actions">
          <button type="submit" className="primary" aria-disabled={saving || isLoading || undefined}>
            {t(saving ? 'saving' : 'save')}
          </button>
          <a className="button" href={record ? recordPath(document.key, record.id) : listPath(document.key)}>
            {t('cancel')}
          </a>
        </div>
      </form>
    </>
  )
}
