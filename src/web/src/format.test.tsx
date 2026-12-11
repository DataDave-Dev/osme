// SPDX-License-Identifier: LGPL-3.0-or-later
import { describe, expect, test } from 'vitest'
import { formatDateTime, formatNumber } from './format'

describe('format', () => {
  test('formats numbers according to active language', () => {
    expect(formatNumber(1234.5, 'en')).toBe('1,234.5')
    expect(formatNumber(1234.5, 'es')).toMatch(/1[.,\s]?234[.,]5/)
  })

  test('formats dates according to active language', () => {
    const iso = '2026-12-10T18:30:00Z'
    const esText = formatDateTime(iso, 'es')
    const enText = formatDateTime(iso, 'en')
    expect(esText.length).toBeGreaterThan(0)
    expect(enText.length).toBeGreaterThan(0)
    expect(esText).not.toBe(enText)
  })
})
