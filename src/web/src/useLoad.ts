// SPDX-License-Identifier: LGPL-3.0-or-later
import { type Dispatch, type SetStateAction, useEffect, useState } from 'react'
import { useLanguage } from './messages'

export type Load<T> = { status: 'loading' } | { status: 'error'; error: unknown } | { status: 'ready'; data: T }

/**
 * Runs `load` whenever `key` changes, and again on `retry`. Another language asks for the same
 * again: what was shown stays while it travels, and if it does not come, so nothing typed is lost.
 */
export function useLoad<T>(key: string, load: () => Promise<T>, family?: string): { state: Load<T>; retry: () => void } {
  const { language } = useLanguage()
  const [attempt, setAttempt] = useState(0)
  const asked = `${attempt}:${key}`
  const request = key === 'session' ? asked : `${asked}:${language}`
  const [settled, setSettled] = useState<{ request: string; asked: string; family?: string; state: Load<T> }>()

  useEffect(() => {
    let current = true
    load().then(
      (data) => current && setSettled({ request, asked, family, state: { status: 'ready', data } }),
      (error: unknown) =>
        current &&
        setSettled((before) =>
          before?.asked === asked && before.state.status === 'ready' ? { ...before, request } : { request, asked, family, state: { status: 'error', error } },
        ),
    )
    return () => {
      current = false
    }
    // `load` is a fresh closure on every render; `request` says when it really changed.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [request])

  // An answer to an earlier request is not an answer to this one.
  // Unless both are of the same family, or the same in another language: then what was shown stays
  // while the new answer travels, so the screen does not jump nor lose the cursor or what was typed.
  const stays = settled?.state.status === 'ready' && (settled.asked === asked || (family !== undefined && settled.family === family))
  const state: Load<T> = settled?.request === request || stays ? settled!.state : { status: 'loading' }
  return { state, retry: () => setAttempt((n) => n + 1) }
}

/**
 * What a screen keeps of what was loaded, to change it by itself. When it is loaded anew, in
 * another language, it starts again from there; `onAnew` is told, with what there was, to bring along
 * what goes with it.
 */
export function useLoaded<T>(loaded: T, onAnew?: (loaded: T, before: T) => void): [T, Dispatch<SetStateAction<T>>] {
  const [value, setValue] = useState(loaded)
  const [from, setFrom] = useState(loaded)
  if (from !== loaded) {
    setFrom(loaded)
    setValue(loaded)
    onAnew?.(loaded, value)
  }
  return [value, setValue]
}
