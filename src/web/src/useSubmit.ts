// SPDX-License-Identifier: LGPL-3.0-or-later
import { type FormEvent, useRef, useState } from 'react'
import { ApiFailure, type FieldError, notSaved } from './api'
import type { MessageKey, Said } from './messages'
import { focusField, onlyMissing } from './required'

/**
 * Sending a form once: while it travels the button is closed, and a rejection comes back as the
 * fields the server points at plus one sentence for the whole form.
 */
export function useSubmit<T>(
  action: () => Promise<T>,
  onDone: (result: T) => void,
  /** Sentences for rejections that are about the whole form, by code. */
  sentences: Partial<Record<string, MessageKey>> = {},
) {
  const [errors, setErrors] = useState<FieldError[]>([])
  const [problem, setProblem] = useState<Said>('')
  const [sending, setSending] = useState(false)
  // State updates wait for a render; the ref closes the door within the same tick.
  const busy = useRef(false)
  const form = useRef<HTMLFormElement>(null)

  /** Stops before sending, with what the interface found by itself. */
  function refuse(found: FieldError[]) {
    setErrors(found)
    setProblem('saveRejected')
    focusFirst(found)
  }

  function focusFirst(found: FieldError[]) {
    const first = found[0]
    if (first) focusField(form.current, first.field)
  }

  /** Forgets what was asked to be filled, once it is; what the server rejected stays. */
  function settle() {
    if (errors.length === 0 || !onlyMissing(errors)) return
    setErrors([])
    setProblem('')
  }

  async function submit(event?: FormEvent) {
    event?.preventDefault()
    if (busy.current) return
    busy.current = true
    setSending(true)
    setErrors([])
    setProblem('')
    try {
      onDone(await action())
    } catch (error) {
      const failure = error instanceof ApiFailure ? error : null
      const rejected = failure?.code === 'validation' ? failure.fields : []
      const sentence = failure && sentences[failure.code]
      setErrors(rejected)
      setProblem(sentence ?? (rejected.length > 0 ? 'saveRejected' : notSaved(error)))
      focusFirst(rejected)
    } finally {
      busy.current = false
      setSending(false)
    }
  }

  const of = (field: string) => errors.filter((error) => error.field === field)
  return { form, errors, of, problem, sending, submit, refuse, settle, setErrors, setProblem }
}
