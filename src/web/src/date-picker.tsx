// SPDX-License-Identifier: LGPL-3.0-or-later
import { Calendar, ChevronLeft, ChevronRight } from 'lucide-react'
import { type KeyboardEvent as ReactKeyboardEvent, useEffect, useLayoutEffect, useRef, useState } from 'react'
import { t, useLanguage, type Language } from './messages'

const ISO_DATE = /^(\d{4})-(\d{2})-(\d{2})$/
const SLASH_DATE = /^(\d{1,2})\/(\d{1,2})\/(\d{4})$/

function pad2(n: number): string {
  return String(n).padStart(2, '0')
}

const isoOf = (date: Date): string => `${String(date.getFullYear()).padStart(4, '0')}-${pad2(date.getMonth() + 1)}-${pad2(date.getDate())}`

function toIsoDate(year: number, month: number, day: number): string | null {
  if (month < 1 || month > 12 || day < 1 || day > 31) return null
  const date = new Date(year, month - 1, day)
  if (date.getFullYear() !== year || date.getMonth() !== month - 1 || date.getDate() !== day) return null
  return isoOf(date)
}

function parseIsoParts(iso: string): { year: number; month: number; day: number } | null {
  const match = ISO_DATE.exec(iso.trim())
  if (!match) return null
  const year = Number(match[1])
  const month = Number(match[2])
  const day = Number(match[3])
  return toIsoDate(year, month, day) ? { year, month, day } : null
}

/** Formats an ISO `yyyy-mm-dd` date in the active UI language (`dd/mm/yyyy` for `es`, `mm/dd/yyyy` for `en`). */
function formatIsoDate(iso: string, lang: Language): string {
  const parts = parseIsoParts(iso)
  if (!parts) return ''
  return lang === 'en'
    ? `${pad2(parts.month)}/${pad2(parts.day)}/${parts.year}`
    : `${pad2(parts.day)}/${pad2(parts.month)}/${parts.year}`
}

/** Parses user-entered text (ISO `yyyy-mm-dd` or localized `dd/mm/yyyy` / `mm/dd/yyyy`) to `yyyy-mm-dd`. */
function parseDateInput(text: string, lang: Language): string | null {
  const trimmed = text.trim()
  if (!trimmed) return null
  const isoParts = parseIsoParts(trimmed)
  if (isoParts) return trimmed

  const slash = SLASH_DATE.exec(trimmed)
  if (!slash) return null
  const first = Number(slash[1])
  const second = Number(slash[2])
  const year = Number(slash[3])
  return lang === 'en' ? toIsoDate(year, first, second) : toIsoDate(year, second, first)
}

/** Where a calendar goes from a day to another; it stays where it is past the years written with four figures. */
const reach = (from: string, to: Date) => (to.getFullYear() < 1000 || to.getFullYear() > 9999 ? from : isoOf(to))

function addDays(iso: string, days: number): string {
  const { year, month, day } = parseIsoParts(iso)!
  return reach(iso, new Date(year, month - 1, day + days))
}

/** The same day some months away, or the last one of a month that is shorter. */
function addMonths(iso: string, months: number): string {
  const { year, month, day } = parseIsoParts(iso)!
  const last = new Date(year, month + months, 0)
  return reach(iso, new Date(last.getFullYear(), last.getMonth(), Math.min(day, last.getDate())))
}

function isOutOfBounds(iso: string, min?: string, max?: string): boolean {
  if (min && iso < min) return true
  if (max && iso > max) return true
  return false
}

const within = (iso: string, min?: string, max?: string): string => (min && iso < min ? min : max && iso > max ? max : iso)

const dateOf = (iso: string) => new Date(`${iso}T00:00`)

/** How many days after the start of its week a date falls: Monday starts it in Spanish and Sunday in English. */
const placeInWeek = (iso: string, language: Language) => (dateOf(iso).getDay() + (language === 'es' ? 6 : 0)) % 7

export interface DateFieldProps {
  id: string
  label: string
  value: string
  min?: string
  max?: string
  onChange: (next: string) => void
}

/** A date typed in the format of the language in sight, or chosen from a calendar in that language. */
export function DateField({ id, label, value, min, max, onChange }: DateFieldProps) {
  const { language } = useLanguage()
  const root = useRef<HTMLDivElement>(null)
  const toggle = useRef<HTMLButtonElement>(null)
  const [editing, setEditing] = useState<string | null>(null)
  // What was left typed and is no date to filter by: it stays in sight with the reason, and counts for nothing.
  // One that exists but does not fit is kept as the date it is, whatever the language it was typed in.
  const [left, setLeft] = useState<{ text: string; iso: string | null } | null>(null)
  // What is no date in a language may be one in the other.
  const readAnew = left && !left.iso ? parseDateInput(left.text, language) : null
  if (left && readAnew) setLeft({ ...left, iso: readAnew })
  const wrong = left && left.iso !== value ? left : null
  const [isOpen, setIsOpen] = useState(false)

  // The other end of a range moved and now it fits.
  useEffect(() => {
    if (left?.iso && !isOutOfBounds(left.iso, min, max)) onChange(left.iso)
    // `onChange` is a fresh closure on every render and always does the same.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [left, min, max])

  useEffect(() => {
    if (!isOpen) return
    const onPointerDown = (event: MouseEvent) => {
      if (!root.current?.contains(event.target as Node)) setIsOpen(false)
    }
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') close()
    }
    document.addEventListener('mousedown', onPointerDown)
    document.addEventListener('keydown', onKeyDown)
    return () => {
      document.removeEventListener('mousedown', onPointerDown)
      document.removeEventListener('keydown', onKeyDown)
    }
  }, [isOpen])

  /** The calendar goes away with the cursor in it: it goes back to the button that opened it. */
  function close() {
    setIsOpen(false)
    toggle.current?.focus()
  }

  function leave() {
    if (editing === null) return
    setEditing(null)
    const iso = parseDateInput(editing, language)
    if (editing.trim() === '' || (iso && !isOutOfBounds(iso, min, max))) return
    setLeft({ text: editing, iso })
    onChange('')
  }

  const reason = !wrong
    ? null
    : !wrong.iso
      ? t('error.no_such_date', { format: t('datePlaceholder') })
      : min && wrong.iso < min
        ? t('error.date_before', { date: formatIsoDate(min, language) })
        : t('error.date_after', { date: formatIsoDate(max ?? '', language) })

  return (
    <div
      ref={root}
      className="field date-field"
      onBlur={(event) => {
        // Going on with the keyboard leaves nothing open behind.
        if (event.relatedTarget && !event.currentTarget.contains(event.relatedTarget)) setIsOpen(false)
      }}
    >
      <label htmlFor={id}>{label}</label>
      <div className="date-control">
        <input
          id={id}
          type="text"
          placeholder={t('datePlaceholder')}
          value={editing ?? (wrong ? (wrong.iso ? formatIsoDate(wrong.iso, language) : wrong.text) : formatIsoDate(value, language))}
          aria-invalid={reason ? true : undefined}
          aria-describedby={reason ? `${id}-error` : undefined}
          onChange={(event) => {
            const text = event.target.value
            setEditing(text)
            setLeft(null)
            const iso = parseDateInput(text, language)
            if (text.trim() === '') onChange('')
            else if (iso && !isOutOfBounds(iso, min, max)) onChange(iso)
          }}
          onBlur={leave}
        />
        <button
          ref={toggle}
          type="button"
          className="date-toggle"
          aria-label={t('openCalendarOf', { label })}
          aria-expanded={isOpen}
          aria-haspopup="dialog"
          onClick={() => setIsOpen(!isOpen)}
        >
          <Calendar size={16} aria-hidden="true" />
        </button>
      </div>
      {reason && (
        <p className="field-error" id={`${id}-error`} role="alert">
          {reason}
        </p>
      )}
      {isOpen && (
        <CalendarPopover
          label={label}
          value={value}
          min={min}
          max={max}
          canClear={value !== '' || wrong !== null}
          onChoose={(next) => {
            setLeft(null)
            onChange(next)
            close()
          }}
        />
      )}
    </div>
  )
}

interface CalendarPopoverProps extends Pick<DateFieldProps, 'label' | 'value' | 'min' | 'max'> {
  canClear: boolean
  /** The day chosen, or nothing when the date is cleared. */
  onChoose: (iso: string) => void
}

/**
 * The days of a month. It takes the cursor when it opens: the arrows go by days and weeks, Home and
 * End to the ends of the week, Page Up and Page Down by months, and Enter chooses.
 */
function CalendarPopover({ label, value, min, max, canClear, onChoose }: CalendarPopoverProps) {
  const { language } = useLanguage()
  const [today] = useState(() => isoOf(new Date()))
  const [cursor, setCursor] = useState(() => within(value || today, min, max))
  const [isAtEnd, setIsAtEnd] = useState(false)
  const box = useRef<HTMLDivElement>(null)
  // The cursor of the page goes along when the keyboard moved the day, not when the month was changed with its buttons.
  const isFollowing = useRef(true)

  // Hung from the left of the field, unless there it would go past the edge of what is seen, which a scroll bar takes from.
  useLayoutEffect(() => setIsAtEnd(box.current!.getBoundingClientRect().right > document.documentElement.clientWidth), [])

  useEffect(() => {
    if (isFollowing.current) box.current?.querySelector<HTMLElement>('.date-grid [tabindex="0"]')?.focus()
    isFollowing.current = false
  }, [cursor])

  const { year, month } = parseIsoParts(cursor)!
  const firstOfMonth = isoOf(new Date(year, month - 1, 1))
  const days = Array.from({ length: 42 }, (_, i) => {
    const date = new Date(year, month - 1, 1 - placeInWeek(firstOfMonth, language) + i)
    const iso = isoOf(date)
    return { date, iso, isOutside: iso.slice(0, 7) !== cursor.slice(0, 7), isDisabled: isOutOfBounds(iso, min, max) }
  })
  // One day is reached with Tab: the one with the cursor or, where it cannot be chosen, the first that can.
  const reachable = (days.find((day) => day.iso === cursor && !day.isDisabled) ?? days.find((day) => !day.isOutside && !day.isDisabled))?.iso

  const text = (date: Date, options: Intl.DateTimeFormatOptions) => new Intl.DateTimeFormat(language, options).format(date)
  const monthName = text(dateOf(firstOfMonth), { month: 'long', year: 'numeric' })

  function moveBy(event: ReactKeyboardEvent) {
    if (!reachable) return
    const place = placeInWeek(reachable, language)
    const targets: Record<string, string> = {
      ArrowLeft: addDays(reachable, -1),
      ArrowRight: addDays(reachable, 1),
      ArrowUp: addDays(reachable, -7),
      ArrowDown: addDays(reachable, 7),
      Home: addDays(reachable, -place),
      End: addDays(reachable, 6 - place),
      PageUp: addMonths(reachable, -1),
      PageDown: addMonths(reachable, 1),
    }
    const target = targets[event.key]
    if (!target) return
    event.preventDefault()
    const next = within(target, min, max)
    if (next === cursor) return
    isFollowing.current = true
    setCursor(next)
  }

  return (
    <div ref={box} className={isAtEnd ? 'date-popover end' : 'date-popover'} role="dialog" aria-label={label}>
      <div className="date-head">
        <button type="button" className="icon" aria-label={t('previousMonth')} onClick={() => setCursor(addMonths(cursor, -1))}>
          <ChevronLeft size={16} aria-hidden="true" />
        </button>
        <strong aria-live="polite">{monthName}</strong>
        <button type="button" className="icon" aria-label={t('nextMonth')} onClick={() => setCursor(addMonths(cursor, 1))}>
          <ChevronRight size={16} aria-hidden="true" />
        </button>
      </div>
      <div className="date-weekdays" aria-hidden="true">
        {days.slice(0, 7).map((day) => (
          <span key={day.iso}>{text(day.date, { weekday: 'short' })}</span>
        ))}
      </div>
      <div className="date-grid" role="group" aria-label={monthName} onKeyDown={moveBy}>
        {days.map((day) => (
          <button
            key={day.iso}
            type="button"
            className={day.isOutside ? 'outside' : undefined}
            tabIndex={day.iso === reachable ? 0 : -1}
            aria-label={text(day.date, { dateStyle: 'full' })}
            aria-pressed={day.iso === value}
            aria-current={day.iso === today ? 'date' : undefined}
            disabled={day.isDisabled}
            onClick={() => onChoose(day.iso)}
          >
            {day.date.getDate()}
          </button>
        ))}
      </div>
      <div className="date-foot">
        <button type="button" className="link" disabled={isOutOfBounds(today, min, max)} onClick={() => onChoose(today)}>
          {t('today')}
        </button>
        <button type="button" className="link" disabled={!canClear} onClick={() => onChoose('')}>
          {t('clearDate')}
        </button>
      </div>
    </div>
  )
}
