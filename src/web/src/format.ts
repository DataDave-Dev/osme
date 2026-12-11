// SPDX-License-Identifier: LGPL-3.0-or-later
import type { Language } from './messages'

export function formatDateTime(iso: string, lang: Language): string {
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return iso
  return new Intl.DateTimeFormat(lang, { dateStyle: 'medium', timeStyle: 'short' }).format(date)
}

export function formatNumber(value: number, lang: Language): string {
  return new Intl.NumberFormat(lang).format(value)
}
