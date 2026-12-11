// SPDX-License-Identifier: LGPL-3.0-or-later
import { useEffect, useState } from 'react'
import { useLanguage } from './messages'

export type Load<T> = { status: 'loading' } | { status: 'error'; error: unknown } | { status: 'ready'; data: T }

/** Runs `load` whenever `key` changes, and again on `retry`. */
export function useLoad<T>(key: string, load: () => Promise<T>, family?: string): { state: Load<T>; retry: () => void } {
  const { language } = useLanguage()
  const [attempt, setAttempt] = useState(0)
  const request = key === 'session' ? `${attempt}:${key}` : `${attempt}:${key}:${language}`
  const [settled, setSettled] = useState<{ request: string; family?: string; state: Load<T> }>()

  useEffect(() => {
    let current = true
    load().then(
      (data) => current && setSettled({ request, family, state: { status: 'ready', data } }),
      (error: unknown) => current && setSettled({ request, family, state: { status: 'error', error } }),
    )
    return () => {
      current = false
    }
    // `load` is a fresh closure on every render; `request` says when it really changed.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [request])

  // An answer to an earlier request is not an answer to this one.
  // Unless both are of the same family: then what was shown stays while the new answer travels,
  // so the screen does not jump nor lose the cursor each time the same thing is asked again.
  const stays = family !== undefined && settled?.family === family && settled.state.status === 'ready'
  const state: Load<T> = settled?.request === request || stays ? settled!.state : { status: 'loading' }
  return { state, retry: () => setAttempt((n) => n + 1) }
}
