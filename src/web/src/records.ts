// SPDX-License-Identifier: LGPL-3.0-or-later
import { ApiFailure, type DocumentDescription, type DocumentRecord, type HistoryEntry, notSaved, type ShownChange } from './api'
import { formatDateTime as formatDateTimeFor, formatNumber } from './format'
import { getLanguage, type MessageKey, t } from './messages'

// What the screens of a record share about it: its state, its text and its changes in words.

/** The state a record is in, when its document has states. */
export const statusOf = (document: DocumentDescription, record: DocumentRecord) =>
  document.states ? (record.status as string | null) : null

/** True when the record is in a state that takes no change at all. */
export const isFinal = (document: DocumentDescription, record: DocumentRecord) =>
  document.states?.find((state) => state.value === statusOf(document, record))?.isFinal === true

/** What a record holds in a field, as the text a control shows. */
export const textOf = (record: DocumentRecord, name: string) => (typeof record[name] === 'string' ? (record[name] as string) : '')

/** A changed field in words: what it holds now, and what it held when there was something before. */
export function changeText(change: ShownChange, action: HistoryEntry['action']): string {
  // Of a file that was removed there is nothing new to say: the movement names what it was.
  if (action === 'detach') return t('history.set', { label: change.label, new: change.old ?? t('nothing') })
  const now = change.new ?? t('nothing')
  return action === 'create' || (change.old === null && change.new !== null)
    ? t('history.set', { label: change.label, new: now })
    : t('history.change', { label: change.label, old: change.old ?? t('nothing'), new: now })
}

/** An instant the way every screen shows it: the day and the time, in the language and the time of whoever looks. */
export const formatDateTime = (instant: string) => formatDateTimeFor(instant, getLanguage())

/**
 * The size of a file as a person reads it: "64 B", "47 KB" or "1.5 MB", one decimal at most.
 * The same the change log of the server writes (change 0-3-3, decision 23).
 */
export function formatSize(bytes: number): string {
  const [n, unit] = bytes < 1024 ? [bytes, 'B'] : bytes < 1024 * 1024 ? [bytes / 1024, 'KB'] : [bytes / (1024 * 1024), 'MB']
  return t('fileSize', { n: formatNumber(Number(n.toFixed(1)), getLanguage()), unit })
}

/** Why an action on a value did not go through, as the screen says it. */
export type CatalogProblem = { kind: 'conflict' } | { kind: 'failed'; reason: MessageKey }

export function catalogProblemOf(error: unknown): CatalogProblem {
  const code = error instanceof ApiFailure ? error.code : ''
  if (code === 'conflict') return { kind: 'conflict' }
  const refusal = `refusal.${code}`
  return { kind: 'failed', reason: refusal === 'refusal.is_default' || refusal === 'refusal.inactive' ? refusal : notSaved(error) }
}
