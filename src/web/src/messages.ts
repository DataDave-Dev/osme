// SPDX-License-Identifier: LGPL-3.0-or-later
import { createContext, createElement, type ReactNode, useContext, useEffect, useState } from 'react'
import type { FieldDescription, FieldError } from './api'
import { en } from './locales/en'
import { es, type MessageKey } from './locales/es'

export type { MessageKey }
export type Language = 'es' | 'en'
export const STORAGE_KEY = 'osme.language'

const dictionaries = { es, en } as const

export function detectLanguage(languages?: readonly string[]): Language {
  const list = languages ?? (typeof navigator !== 'undefined' ? (navigator.languages?.length ? navigator.languages : [navigator.language]) : [])
  for (const tag of list) {
    const primary = tag?.trim().split(/[-_]/)[0]?.toLowerCase()
    if (primary === 'es' || primary === 'en') return primary
  }
  return 'es'
}

export function getLanguage(): Language {
  try {
    const stored = typeof window !== 'undefined' ? window.localStorage.getItem(STORAGE_KEY) : null
    if (stored === 'es' || stored === 'en') return stored
  } catch {
    // Storage may be unavailable; fall back to browser detection.
  }
  return detectLanguage()
}

let currentLanguage: Language = getLanguage()
if (typeof document !== 'undefined') document.documentElement.lang = currentLanguage

export function setLanguage(lang: Language) {
  currentLanguage = lang
  try {
    if (typeof window !== 'undefined') window.localStorage.setItem(STORAGE_KEY, lang)
  } catch {
    // Ignore storage errors.
  }
  if (typeof document !== 'undefined') document.documentElement.lang = lang
}

interface LanguageContextValue {
  language: Language
  changeLanguage: (lang: Language) => void
}

const LanguageContext = createContext<LanguageContextValue>({
  language: currentLanguage,
  changeLanguage: (lang) => setLanguage(lang),
})

export function LanguageProvider({ children }: { children: ReactNode }) {
  const [language, setLangState] = useState<Language>(getLanguage)

  useEffect(() => {
    currentLanguage = language
    document.documentElement.lang = language
  }, [language])

  const changeLanguage = (next: Language) => {
    setLanguage(next)
    setLangState(next)
  }

  return createElement(LanguageContext.Provider, { value: { language, changeLanguage } }, children)
}

export const useLanguage = () => useContext(LanguageContext)

export function t(key: MessageKey, values: Record<string, string | number> = {}): string {
  const dict = dictionaries[currentLanguage]
  return dict[key].replace(/\{(\w+)\}/g, (_, name: string) => String(values[name] ?? ''))
}

/** How an account is called: by the name of its person, or as the system account, which has none. */
export const nameOf = (account: { name: string | null }): string => account.name ?? t('systemAccount')

/** The text of a key the server names (a role, a view), or the name itself when there is none. */
export function named(prefix: 'role' | 'view', name: string): string {
  const key = `${prefix}.${name}`
  const dict = dictionaries[currentLanguage]
  return key in dict ? t(key as MessageKey) : name
}

/** Words a rejection code from the server for the person filling the form. */
export function describeError(error: FieldError, field?: FieldDescription): string {
  const dict = dictionaries[currentLanguage]
  const bare = `error.${error.code}.bare`
  const none = `error.${error.code}.none`
  const key =
    error.options?.length === 0 && none in dict ? none : error.maxLength == null && bare in dict ? bare : `error.${error.code}`
  const labels = (error.options ?? []).map(
    (value) => field?.options?.find((option) => option.value === value)?.label ?? value,
  )
  return t(key in dict ? (key as MessageKey) : 'error.other', {
    field: error.field,
    maxLength: error.maxLength ?? '',
    options: labels.join(', '),
  })
}
