// SPDX-License-Identifier: LGPL-3.0-or-later
import type { ReactNode } from 'react'
import type { FieldError } from './api'
import { describeError, type Said, t } from './messages'
import { brokenPasswordRules, RULES, splitPasswordErrors } from './password-rules'
import { standing } from './required'
import { Notice } from './ui'

interface TextFieldProps {
  name: string
  label: string
  value: string
  onChange: (value: string) => void
  /** Rejections of this field; a field can break several rules at once. */
  errors?: FieldError[]
  /** Said instead of the server's reasons, for what the interface checks by itself. */
  problem?: string
  type?: 'text' | 'password'
  hint?: string
  autoComplete?: string
  readOnly?: boolean
  /** Must be filled: marked with an asterisk, or only told to a screen reader when 'unmarked' (the sign-in, decision 0033). */
  required?: boolean | 'unmarked'
  /** Said next to the label: nothing is asked of a field that can stay empty. */
  optional?: boolean
  maxLength?: number
  /** A control that lives inside the box, at its end, such as the one that shows a password. */
  control?: ReactNode
  /** Extra content tied to the field, such as the list of password rules. */
  children?: ReactNode
  describedBy?: string
}

/**
 * The label of a field with its mark: an asterisk when it must be filled, "(optional)" when it
 * can stay empty (decision 0033). The asterisk is for the eye; the control says it to a reader.
 */
export function FieldLabel({ htmlFor, required, optional, children }: { htmlFor: string; required?: boolean; optional?: boolean; children: ReactNode }) {
  return (
    <div className="field-label">
      <label htmlFor={htmlFor}>
        {children}
        {optional && <span className="field-optional"> ({t('optional')})</span>}
      </label>
      {required && (
        <span className="required-mark" aria-hidden="true">
          *
        </span>
      )}
    </div>
  )
}

/** A labelled text box with its hint and its rejection reasons. */
export function TextField(props: TextFieldProps) {
  const { name, label, value, onChange, errors = [], problem, type = 'text', hint, children, describedBy } = props
  const id = `f-${name}`
  const said = problem ? [problem] : standing(errors, value).map((error) => describeError(error))
  const described = [hint && `${id}-hint`, describedBy, said.length > 0 && `${id}-error`].filter(Boolean).join(' ')

  const input = (
    <input
      id={id}
      name={name}
      type={type}
      value={value}
      readOnly={props.readOnly}
      maxLength={props.maxLength}
      autoComplete={props.autoComplete}
      aria-required={props.required ? true : undefined}
      aria-invalid={said.length > 0 ? true : undefined}
      aria-describedby={described || undefined}
      onChange={(event) => onChange(event.target.value)}
    />
  )

  return (
    <div className="field">
      <FieldLabel htmlFor={id} required={props.required === true} optional={props.optional}>
        {label}
      </FieldLabel>
      {props.control ? (
        <div className="field-control">
          {input}
          {props.control}
        </div>
      ) : (
        input
      )}
      {hint && (
        <p className="hint" id={`${id}-hint`}>
          {hint}
        </p>
      )}
      {children}
      {said.length > 0 && (
        <p className="field-error" id={`${id}-error`}>
          {said.join(' ')}
        </p>
      )}
    </div>
  )
}

/**
 * The rules of a password, always in sight and judged while it is typed: a rule is marked as kept
 * as soon as it is. A rule turns red only when the server rejected it on saving, and stays red
 * until what is typed keeps it. The server decides; this only tells in advance.
 */
export function PasswordRules({ id, value, broken }: { id: string; value: string; broken: FieldError[] }) {
  const pending = brokenPasswordRules(value)
  return (
    <ul className="rules" id={id}>
      {RULES.map((rule) => {
        const isKept = value !== '' && !rule.codes.some((code) => pending.includes(code))
        const isBroken = !isKept && broken.some((error) => rule.codes.includes(error.code))
        return (
          <li key={rule.key} className={isKept ? 'kept' : isBroken ? 'broken' : undefined}>
            {isKept && <span className="visually-hidden">{t('ruleKept')}</span>}
            {isBroken && <span className="visually-hidden">{t('ruleBroken')}</span>}
            {t(rule.key)}
          </li>
        )
      })}
    </ul>
  )
}

/** A password box with the rules under it; the broken ones are marked instead of repeated as a sentence. */
export function PasswordField(props: Omit<TextFieldProps, 'type' | 'children' | 'describedBy' | 'problem'> & { visible?: boolean }) {
  const { rules, others } = splitPasswordErrors(props.errors ?? [], props.value)
  const rulesId = `f-${props.name}-rules`
  return (
    <TextField
      {...props}
      type={props.visible ? 'text' : 'password'}
      errors={others}
      problem={others.length === 0 && rules.length > 0 ? t('error.password_rules') : undefined}
      describedBy={rulesId}
    >
      <PasswordRules id={rulesId} value={props.value} broken={rules} />
    </TextField>
  )
}

/**
 * The password typed a second time. As soon as it has something, it says whether it matches;
 * empty, it says nothing until saving is tried.
 */
export function RepeatField({ password, ...props }: Omit<TextFieldProps, 'type' | 'children' | 'describedBy' | 'problem'> & { password: string }) {
  const typed = props.value !== ''
  const matches = props.value === password
  return (
    <TextField {...props} type="password" errors={typed ? [] : props.errors} problem={typed && !matches ? t('error.mismatch') : undefined}>
      {typed && matches && (
        <p className="field-ok" role="status">
          {t('passwordsMatch')}
        </p>
      )}
    </TextField>
  )
}

export function FormProblem({ problem, children }: { problem: Said; children?: ReactNode }) {
  if (!problem) return null
  return (
    <Notice tone="danger" role="alert" className="form-problem">
      <p>{t(problem)}</p>
      {children}
    </Notice>
  )
}
