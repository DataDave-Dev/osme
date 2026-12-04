// SPDX-License-Identifier: LGPL-3.0-or-later
import type { FieldDescription, FieldError } from './api'
import { t } from './messages'

// What must be filled is asked for before anything is sent (decision 0033). The server still
// rejects what comes empty: this only says it sooner and in its place.

const REQUIRED = 'required'
// The server trims a few control characters that trim() here leaves: blank must mean the same on both sides.
const SERVER_SPACE = '\u0085\u001c\u001d\u001e\u001f'
// What is not text is blank too: a field name the values do not have may still name something of every object.
export const isBlank = (value: unknown) =>
  typeof value !== 'string' || [...value].every((character) => character.trim() === '' || SERVER_SPACE.includes(character))

/** Of what must be filled, what was left empty or with spaces only, as the rejections the server would give. */
export function missingRequired(required: readonly string[], values: Record<string, string>): FieldError[] {
  return required.filter((name) => isBlank(values[name])).map((field) => ({ field, code: REQUIRED }))
}

/** A field asked to be filled stops saying so as soon as it has something; every other rejection stays. */
export function standing(errors: FieldError[], value: string): FieldError[] {
  return errors.filter((error) => error.code !== REQUIRED || isBlank(value))
}

/** True when all that is marked is what was left empty: filling it settles the form. */
export function onlyMissing(errors: FieldError[]): boolean {
  return errors.every((error) => error.code === REQUIRED)
}

// The types a form draws a control for, said once: the controls themselves are typed by this list.
// A date and time has none, nor does a type this interface does not know.
export const DRAWN = ['text', 'long_text', 'option', 'reference'] as const
export type DrawnType = (typeof DRAWN)[number]

/** True when a form draws a control for the field: only those can be filled, marked or asked for. */
export const hasControl = (field: FieldDescription): field is FieldDescription & { type: DrawnType } =>
  !field.readOnly && (DRAWN as readonly string[]).includes(field.type)

/**
 * Holds a form back before anything is sent: marks every required field left empty, says so on
 * the form and takes the cursor to the first one. True when it held; the one place that does it.
 */
export function holdBack(
  within: ParentNode | null,
  required: readonly string[],
  values: Record<string, string>,
  mark: { setErrors: (errors: FieldError[]) => void; setProblem: (problem: string) => void },
): boolean {
  const missing = missingRequired(required, values)
  if (missing.length === 0) return false
  mark.setErrors(missing)
  mark.setProblem(t('saveRejected'))
  focusField(within, missing[0]!.field)
  return true
}

/** What the form still has to say: its notice goes with the last mark of something left empty. */
export function standingProblem(problem: string, errors: FieldError[], values: Record<string, string>): string {
  const isSettled = errors.length > 0 && errors.every((error) => error.code === REQUIRED && !isBlank(values[error.field]))
  return isSettled ? '' : problem
}

export function focusField(within: ParentNode | null, field: string) {
  within?.querySelector<HTMLElement>(`[name="${CSS.escape(field)}"]`)?.focus()
}
