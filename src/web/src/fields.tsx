// SPDX-License-Identifier: LGPL-3.0-or-later
import type { ReactNode } from 'react'
import { useEffect } from 'react'
import { api, type FieldDescription, type RecordValue, type Tone, type ValueReference } from './api'
import { FieldLabel } from './forms'
import { formatNumber } from './format'
import { getLanguage, nameOf, t } from './messages'
import { formatDateTime } from './records'
import { type DrawnType, hasControl } from './required'
import { Tag } from './ui'
import { useLoad } from './useLoad'

interface InputProps {
  field: FieldDescription
  value: string
  error?: string
  onChange: (value: string) => void
  /** The document of the field: a reference asks it for the values it accepts. */
  documentKey?: string
  /** What the record points at now: it stays in the list although its catalog no longer offers it. */
  current?: ValueReference | null
  /** Told while the values of a reference are on their way: the form waits for them. */
  onLoading?: (isLoading: boolean) => void
}

const inputId = (field: FieldDescription) => `field-${field.name}`
const errorId = (field: FieldDescription) => `field-${field.name}-error`

/** What every control shares: the label tied to it, the required mark and the rejection reason. */
function controlProps({ field, value, error, onChange }: InputProps) {
  return {
    id: inputId(field),
    name: field.name,
    value,
    'aria-required': field.required,
    'aria-invalid': error ? true : undefined,
    'aria-describedby': error ? errorId(field) : undefined,
    onChange: (event: { target: { value: string } }) => onChange(event.target.value),
  }
}

function TextInput(props: InputProps) {
  return <input type="text" maxLength={props.field.maxLength ?? undefined} {...controlProps(props)} />
}

function LongTextInput(props: InputProps) {
  return <textarea rows={5} maxLength={props.field.maxLength ?? undefined} {...controlProps(props)} />
}

function OptionInput(props: InputProps) {
  return (
    <select {...controlProps(props)}>
      {!props.field.required && <option value="">{t('noOption')}</option>}
      {props.field.options?.map((option) => (
        <option key={option.value} value={option.value}>
          {option.label}
        </option>
      ))}
    </select>
  )
}

/**
 * The values of a catalog in a list: the active ones in the order of the catalog. Creating, the
 * default comes chosen; editing, what the record has, marked when it was deactivated since.
 */
function ReferenceInput(props: InputProps) {
  const { field, value, current, documentKey = '', onChange, onLoading } = props
  const load = useLoad(`${documentKey}/${field.name}`, () => api.fieldValues(documentKey, field.name))
  const values = load.state.status === 'ready' ? load.state.data : null
  const byDefault = values?.find((offered) => offered.isDefault)?.id
  // A required reference is born with the default: the list shows it chosen, so it is its value.
  useEffect(() => {
    if (value === '' && field.required && !current && byDefault) onChange(byDefault)
    // Only when the values arrive: a choice the person makes is never written over.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [byDefault])

  const isLoading = load.state.status === 'loading'
  useEffect(() => {
    onLoading?.(isLoading)
    return () => onLoading?.(false)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [isLoading])

  if (load.state.status === 'error')
    return (
      <p className="field-error values-failed" role="alert">
        <span>{t('valuesFailed')}</span>{' '}
        <button type="button" onClick={load.retry}>
          {t('retry')}
        </button>
      </p>
    )

  const isGone = current && values !== null && values.every((offered) => offered.id !== current.id)
  return (
    <select {...controlProps(props)} aria-busy={values === null || undefined}>
      {!field.required && <option value="">{t('noOption')}</option>}
      {current && (values === null || isGone) && (
        <option value={current.id}>{isGone ? t('inactiveOption', { name: nameOf(current) }) : nameOf(current)}</option>
      )}
      {values?.map((offered) => (
        <option key={offered.id} value={offered.id}>
          {offered.name}
        </option>
      ))}
    </select>
  )
}

// One control per type that is drawn; which types those are is said in required.ts.
const inputs: Record<DrawnType, (props: InputProps) => ReactNode> = {
  text: TextInput, long_text: LongTextInput, option: OptionInput, reference: ReferenceInput,
}

export function FieldInput(props: InputProps) {
  const { field, error } = props
  if (!hasControl(field)) return null
  const Input = inputs[field.type]

  return (
    <div className="field">
      <FieldLabel htmlFor={inputId(field)} required={field.required}>
        {field.label}
      </FieldLabel>
      <Input {...props} />
      {error && (
        <p className="field-error" id={errorId(field)}>
          {error}
        </p>
      )}
    </div>
  )
}


// The tones that say something; neutral says nothing and is shown as plain text.
const MEANINGS: readonly string[] = ['info', 'success', 'warning', 'danger']

/**
 * A name with the tone of its value: a tag when the tone says something, plain text otherwise.
 * Only a tone the interface knows: it becomes a class, and what the server says is not trusted for that.
 */
export function Toned({ tone, children }: { tone: unknown; children: ReactNode }) {
  return typeof tone === 'string' && MEANINGS.includes(tone) ? <Tag tone={tone as Tone}>{children}</Tag> : <>{children}</>
}

/** A stored value, shown the way its type asks. */
export function FieldValue({ field, value }: { field: FieldDescription; value: RecordValue | undefined }) {
  if (value === null || value === undefined || value === '') return <span className="empty-value">{t('nothing')}</span>
  // A value of a catalog a field points at: its name with its tone, never its identifier.
  if (typeof value === 'object' && 'tone' in value) return <Toned tone={value.tone}>{value.name ?? t('nothing')}</Toned>
  // An account a field points at: who it is, by name.
  if (typeof value === 'object') return <>{nameOf(value)}</>
  if (typeof value === 'number') return <>{formatNumber(value, getLanguage())}</>
  if (typeof value === 'boolean') return <>{t(value ? 'yes' : 'no')}</>
  if (field.type === 'datetime') return <time dateTime={value}>{formatDateTime(value)}</time>
  if (field.type === 'option' || field.type === 'state') {
    const option = field.options?.find((candidate) => candidate.value === value)
    // A state is always a tag, also one that means nothing in particular (change 0-3-1, decision 16.11).
    if (field.type === 'state') return <Tag tone={option?.tone && MEANINGS.includes(option.tone) ? option.tone : 'neutral'}>{option?.label ?? value}</Tag>
    // An option says its meaning with colour only when the module declared one.
    // Only a tone the interface knows: the tone becomes a class, and what the server says is not trusted for that.
    if (option?.tone && MEANINGS.includes(option.tone)) return <Tag tone={option.tone}>{option.label}</Tag>
    return <>{option?.label ?? value}</>
  }
  return <>{value}</>
}
