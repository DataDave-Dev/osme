// SPDX-License-Identifier: LGPL-3.0-or-later
import { ArrowDown, ArrowUp } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { api, type CatalogAction, type DocumentDescription, type DocumentRecord } from './api'
import { FieldValue, Toned } from './fields'
import { type MessageKey, t } from './messages'
import { recordPath } from './paths'
import { type CatalogProblem, catalogProblemOf } from './records'
import { Notice, Tag } from './ui'
import { useLoaded } from './useLoad'

// What the screens of a catalog add to those of any document: its order, which value is the
// default, which ones are turned off, and what can be done about it (change 0-3-2). Nothing here
// knows any catalog in particular.

const nameOf = (value: DocumentRecord) => String(value.name ?? '')

/** The tone of a value, when its catalog says which of its fields carries it. */
const toneOf = (document: DocumentDescription, value: DocumentRecord) =>
  document.catalog?.toneField ? value[document.catalog.toneField] : null

/** What the engine keeps of a value, in words: never by colour alone. */
export function CatalogMarks({ value }: { value: DocumentRecord }) {
  return (
    <>
      {value.is_default === true && <Tag>{t('isDefault')}</Tag>}
      {value.is_active === false && <Tag>{t('inactive')}</Tag>}
    </>
  )
}

/** A field of a value: its name goes with the tone of the value; the rest, like any field. */
export function CatalogField({ document, field, value }: { document: DocumentDescription; field: DocumentDescription['fields'][number]; value: DocumentRecord }) {
  return field.name === 'name' ? <Toned tone={toneOf(document, value)}>{nameOf(value)}</Toned> : <FieldValue field={field} value={value[field.name]} />
}

interface CatalogTableProps {
  document: DocumentDescription
  stored: DocumentRecord[]
  onReload: () => void
}

/** The values of a catalog in its order, all of them. Whoever can change it moves each one up or down from here. */
export function CatalogTable({ document, stored, onReload }: CatalogTableProps) {
  const [values, setValues] = useLoaded(stored)
  const [problem, setProblem] = useState<CatalogProblem | null>(null)
  const [sending, setSending] = useState(false)
  // Which value moved and where to: its name is the one it has when it is said, in the language in sight.
  const [said, setSaid] = useState<{ key: 'movedUp' | 'movedDown'; id: string; position: number; n: number } | null>(null)
  // The button that was used, to give it the cursor back once the rows are in their new order.
  const [used, setUsed] = useState<{ id: string; direction: 'up' | 'down'; n: number } | null>(null)
  const table = useRef<HTMLTableElement>(null)
  // A ref and not the state: two clicks in the same tick both read the state of before.
  const isSending = useRef(false)
  useEffect(() => {
    if (!used) return
    const button = (direction: string) => table.current?.querySelector<HTMLElement>(`[data-move="${direction}-${CSS.escape(used.id)}"]`)
    // The first has no way up nor the last one down: then the cursor stays on the contrary one.
    ;(button(used.direction) ?? button(used.direction === 'up' ? 'down' : 'up'))?.focus()
  }, [used])

  const columns = document.fields.filter((field) => field.inList)
  const canMove = document.canUpdate === true
  const movedValue = said && values.find((value) => value.id === said.id)

  // The buttons are never disabled, only said to be busy: a move that fails leaves the cursor where it was.
  async function move(value: DocumentRecord, direction: 'up' | 'down') {
    if (isSending.current) return
    isSending.current = true
    setSending(true)
    setProblem(null)
    try {
      const moved = await api.catalogMove(document.key, value.id, direction, value.version)
      // The one it swapped with changed too: the list is asked for again, without leaving it.
      // If it cannot be read, the move is saved all the same: the screen loads again and says nothing failed.
      const again = await api.list(document.key).catch(() => null)
      if (again === null) return onReload()
      setValues(again)
      setSaid((before) => ({ key: direction === 'up' ? 'movedUp' : 'movedDown', id: value.id, position: Number(moved.position), n: (before?.n ?? 0) + 1 }))
      setUsed((before) => ({ id: value.id, direction, n: (before?.n ?? 0) + 1 }))
    } catch (error) {
      setProblem(catalogProblemOf(error))
    } finally {
      isSending.current = false
      setSending(false)
    }
  }

  return (
    <>
      <p role="status" className="visually-hidden">
        {movedValue && <span key={said!.n}>{t(said!.key, { name: nameOf(movedValue), n: said!.position })}</span>}
      </p>
      {problem && (
        <Notice tone={problem.kind === 'failed' ? 'danger' : 'warning'} role="alert">
          <p>{t(problem.kind === 'failed' ? problem.reason : 'changedElsewhere')}</p>
          {problem.kind === 'conflict' && (
            <button type="button" onClick={onReload}>
              {t('reload')}
            </button>
          )}
        </Notice>
      )}
      <div className="panel table-scroll">
        <table ref={table}>
          <thead>
            <tr>
              {columns.map((field) => (
                <th key={field.name} scope="col">
                  {field.label}
                </th>
              ))}
              {canMove && <th scope="col">{t('order')}</th>}
            </tr>
          </thead>
          <tbody>
            {values.map((value, index) => (
              <tr key={value.id}>
                {columns.map((field, column) => (
                  <td key={field.name} data-label={column > 0 ? field.label : undefined}>
                    {column === 0 ? (
                      <span className="catalog-name">
                        <a href={recordPath(document.key, value.id)}>
                          <CatalogField document={document} field={field} value={value} />
                        </a>
                        <CatalogMarks value={value} />
                      </span>
                    ) : (
                      <CatalogField document={document} field={field} value={value} />
                    )}
                  </td>
                ))}
                {canMove && (
                  <td className="order" data-label={t('order')}>
                    <span className="action-group">
                      {index > 0 && (
                        <button
                          type="button"
                          data-move={`up-${value.id}`}
                          aria-label={t('moveUpOf', { name: nameOf(value) })}
                          aria-disabled={sending || undefined}
                          onClick={() => void move(value, 'up')}
                        >
                          <ArrowUp aria-hidden="true" size={15} />
                          {t('moveUp')}
                        </button>
                      )}
                      {index < values.length - 1 && (
                        <button
                          type="button"
                          data-move={`down-${value.id}`}
                          aria-label={t('moveDownOf', { name: nameOf(value) })}
                          aria-disabled={sending || undefined}
                          onClick={() => void move(value, 'down')}
                        >
                          <ArrowDown aria-hidden="true" size={15} />
                          {t('moveDown')}
                        </button>
                      )}
                    </span>
                  </td>
                )}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}

const DONE: Record<CatalogAction, MessageKey> = { deactivate: 'deactivated', activate: 'reactivated', 'make-default': 'madeDefault' }

interface CatalogActionsProps {
  document: DocumentDescription
  value: DocumentRecord
  disabled: boolean
  /** Sends the action; the detail keeps what comes back and says what went through. */
  onAct: (action: CatalogAction, done: MessageKey) => void
}

/**
 * What a value of a catalog offers besides editing it: a deactivated one, to come back; an
 * active one that is not the default, to be turned off or made the default. Never to be deleted.
 */
export function CatalogActions({ value, disabled, onAct }: CatalogActionsProps) {
  const act = (action: CatalogAction) => onAct(action, DONE[action])
  if (value.is_active === false)
    return (
      <button type="button" aria-disabled={disabled || undefined} onClick={() => act('activate')}>
        {t('reactivateValue')}
      </button>
    )
  if (value.is_default === true) return null
  return (
    <span className="action-group">
      <button type="button" aria-disabled={disabled || undefined} onClick={() => act('deactivate')}>
        {t('deactivateValue')}
      </button>
      <button type="button" aria-disabled={disabled || undefined} onClick={() => act('make-default')}>
        {t('makeDefault')}
      </button>
    </span>
  )
}
