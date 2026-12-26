// SPDX-License-Identifier: LGPL-3.0-or-later
import { expect, test } from 'vitest'
import { formatDateTime, formatNumber } from './format'

test('a number takes the separators of the language', () => {
  expect(formatNumber(12345.5, 'es')).toBe('12.345,5')
  expect(formatNumber(12345.5, 'en')).toBe('12,345.5')
})

test('a date takes the order of the language, and both say the same instant in the time zone of the browser', () => {
  const noon = new Date(2026, 11, 9, 18, 30)
  // Between the time and its "PM" goes a narrow space, which is not the one of the keyboard.
  const shown = (language: 'es' | 'en') => formatDateTime(noon.toISOString(), language).replace(/\s/g, ' ')

  expect(shown('es')).toBe('9 dic 2026, 18:30')
  expect(shown('en')).toBe('Dec 9, 2026, 6:30 PM')
})

test('what is no date is shown as it came', () => {
  expect(formatDateTime('soon', 'en')).toBe('soon')
})
