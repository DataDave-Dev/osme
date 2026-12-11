// SPDX-License-Identifier: LGPL-3.0-or-later
import { Calendar, ChevronLeft, ChevronRight } from 'lucide-react'
import { useEffect, useMemo, useRef, useState } from 'react'
import { t, useLanguage, type Language } from './messages'

const ISO_DATE = /^(\d{4})-(\d{2})-(\d{2})$/
const SLASH_DATE = /^(\d{1,2})\/(\d{1,2})\/(\d{4})$/

function pad2(n: number): string {
  return String(n).padStart(2, '0')
}

function toIsoDate(year: number, month: number, day: number): string | null {
  if (month < 1 || month > 12 || day < 1 || day > 31) return null
  const date = new Date(year, month - 1, day)
  if (date.getFullYear() !== year || date.getMonth() !== month - 1 || date.getDate() !== day) return null
  return `${year}-${pad2(month)}-${pad2(day)}`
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
  if (isoParts) return `${isoParts.year}-${pad2(isoParts.month)}-${pad2(isoParts.day)}`

  const slash = SLASH_DATE.exec(trimmed)
  if (!slash) return null
  const first = Number(slash[1])
  const second = Number(slash[2])
  const year = Number(slash[3])
  return lang === 'en' ? toIsoDate(year, first, second) : toIsoDate(year, second, first)
}

function todayIso(): string {
  const now = new Date()
  return `${now.getFullYear()}-${pad2(now.getMonth() + 1)}-${pad2(now.getDate())}`
}

function isOutOfBounds(iso: string, min?: string, max?: string): boolean {
  if (min && iso < min) return true
  if (max && iso > max) return true
  return false
}

export interface DateFieldProps {
  id: string
  label: string
  value: string
  min?: string
  max?: string
  onChange: (next: string) => void
}

export function DateField({ id, label, value, min, max, onChange }: DateFieldProps) {
  const { language } = useLanguage()
  const locale = language === 'en' ? 'en-US' : 'es-MX'
  const rootRef = useRef<HTMLDivElement>(null)
  const [editing, setEditing] = useState<string | null>(null)
  const [open, setOpen] = useState(false)
  const [view, setView] = useState(() => {
    const parsed = parseIsoParts(value)
    if (parsed) return { year: parsed.year, month: parsed.month - 1 }
    const now = new Date()
    return { year: now.getFullYear(), month: now.getMonth() }
  })

  const displayValue = editing ?? formatIsoDate(value, language)

  useEffect(() => {
    if (!open) return
    const onPointerDown = (event: MouseEvent) => {
      if (rootRef.current && !rootRef.current.contains(event.target as Node)) setOpen(false)
    }
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setOpen(false)
    }
    document.addEventListener('mousedown', onPointerDown)
    document.addEventListener('keydown', onKeyDown)
    return () => {
      document.removeEventListener('mousedown', onPointerDown)
      document.removeEventListener('keydown', onKeyDown)
    }
  }, [open])

  const weekStart = language === 'es' ? 1 : 0

  const weekdays = useMemo(() => {
    const fmt = new Intl.DateTimeFormat(locale, { weekday: 'short' })
    return Array.from({ length: 7 }, (_, i) => {
      const dayOfWeek = (weekStart + i) % 7
      // 2024-01-07 was a Sunday, so + dayOfWeek gives exact Sunday..Saturday
      return fmt.format(new Date(2024, 0, 7 + dayOfWeek))
    })
  }, [locale, weekStart])

  const monthTitle = useMemo(
    () => new Intl.DateTimeFormat(locale, { month: 'long', year: 'numeric' }).format(new Date(view.year, view.month, 1)),
    [locale, view.year, view.month],
  )

  const days = useMemo(() => {
    const firstDayOfMonth = new Date(view.year, view.month, 1)
    const offset = (firstDayOfMonth.getDay() - weekStart + 7) % 7
    const startDate = new Date(view.year, view.month, 1 - offset)
    return Array.from({ length: 42 }, (_, i) => {
      const d = new Date(startDate.getFullYear(), startDate.getMonth(), startDate.getDate() + i)
      const iso = `${d.getFullYear()}-${pad2(d.getMonth() + 1)}-${pad2(d.getDate())}`
      return {
        iso,
        day: d.getDate(),
        outside: d.getMonth() !== view.month,
        disabled: isOutOfBounds(iso, min, max),
      }
    })
  }, [view.year, view.month, weekStart, min, max])

  const today = todayIso()
  const todayDisabled = isOutOfBounds(today, min, max)

  const openCalendar = () => {
    if (!open) {
      const parsed = parseIsoParts(value)
      if (parsed) {
        setView({ year: parsed.year, month: parsed.month - 1 })
      } else {
        const now = new Date()
        setView({ year: now.getFullYear(), month: now.getMonth() })
      }
    }
    setOpen((prev) => !prev)
  }

  const shiftMonth = (delta: number) => {
    setView((prev) => {
      const d = new Date(prev.year, prev.month + delta, 1)
      return { year: d.getFullYear(), month: d.getMonth() }
    })
  }

  return (
    <div ref={rootRef} className="field date-field">
      <label htmlFor={id}>{label}</label>
      <div className="date-control">
        <input
          id={id}
          type="text"
          placeholder={t('datePlaceholder')}
          value={displayValue}
          onChange={(event) => {
            const text = event.target.value
            setEditing(text)
            if (text.trim() === '') {
              onChange('')
              return
            }
            const parsed = parseDateInput(text, language)
            if (parsed && !isOutOfBounds(parsed, min, max)) onChange(parsed)
          }}
          onBlur={() => setEditing(null)}
        />
        <button
          type="button"
          className="date-toggle"
          aria-label={t('openCalendarOf', { label })}
          aria-expanded={open}
          aria-haspopup="dialog"
          onClick={openCalendar}
        >
          <Calendar size={16} aria-hidden="true" />
        </button>
      </div>
      {open && (
        <div className="date-popover" role="dialog" aria-label={label}>
          <div className="date-head">
            <button type="button" className="icon" aria-label={t('previousMonth')} onClick={() => shiftMonth(-1)}>
              <ChevronLeft size={16} aria-hidden="true" />
            </button>
            <strong>{monthTitle}</strong>
            <button type="button" className="icon" aria-label={t('nextMonth')} onClick={() => shiftMonth(1)}>
              <ChevronRight size={16} aria-hidden="true" />
            </button>
          </div>
          <div className="date-weekdays" aria-hidden="true">
            {weekdays.map((day) => (
              <span key={day}>{day}</span>
            ))}
          </div>
          <div className="date-grid">
            {days.map((cell) => (
              <button
                key={cell.iso}
                type="button"
                className={cell.outside ? 'outside' : undefined}
                data-selected={cell.iso === value || undefined}
                data-today={cell.iso === today || undefined}
                disabled={cell.disabled}
                onClick={() => {
                  onChange(cell.iso)
                  setEditing(null)
                  setOpen(false)
                }}
              >
                {cell.day}
              </button>
            ))}
          </div>
          <div className="date-foot">
            <button
              type="button"
              className="link"
              disabled={todayDisabled}
              onClick={() => {
                onChange(today)
                setEditing(null)
                setOpen(false)
              }}
            >
              {t('today')}
            </button>
            <button
              type="button"
              className="link"
              disabled={!value}
              onClick={() => {
                onChange('')
                setEditing(null)
                setOpen(false)
              }}
            >
              {t('clearDate')}
            </button>
          </div>
        </div>
      )}
    </div>
  )
}
