// SPDX-License-Identifier: LGPL-3.0-or-later
import { describe, expect, test } from 'vitest'
import { en } from './locales/en'
import { es } from './locales/es'
import { detectLanguage, STORAGE_KEY } from './messages'

const sources: Record<string, string> = import.meta.glob(
  ['./**/*.{ts,tsx}', '!./**/*.test.{ts,tsx}', '!./locales/*.ts'],
  { query: '?raw', import: 'default', eager: true },
)

function findHardcodedTexts(fileName: string, code: string): string[] {
  if (!fileName.endsWith('.tsx')) return []
  const hits: string[] = []
  const hasLetters = (s: string) => /\p{L}/u.test(s)

  // Strip single-line and multi-line comments
  const cleaned = code.replace(/\/\*[\s\S]*?\*\//g, '').replace(/(^|[^:])\/\/.*$/gm, '$1')

  // 1. Visible attributes with literal strings: aria-label="...", placeholder="...", title="...", alt="..."
  for (const m of cleaned.matchAll(/\b(aria-label|placeholder|title|alt)\s*=\s*(?:"([^"]+)"|'([^']+)'|\{\s*['"]([^'"]+)['"]\s*\})/g)) {
    const val = (m[2] ?? m[3] ?? m[4] ?? '').trim()
    if (val && hasLetters(val)) hits.push(`${fileName}: ${m[1]}="${val}"`)
  }

  // 2. Literal string children in JSX: <Tag ...>text</Tag>
  for (const m of cleaned.matchAll(/<([A-Za-z][\w.]*)(?:\s[^>]*)?>([^<>{}]+)<\/\1>/g)) {
    const text = m[2].trim()
    if (text && hasLetters(text) && !/^[=<>!&|+\-*/.,:;()[\]]+$/.test(text)) {
      hits.push(`${fileName}: JsxText "${text}"`)
    }
  }

  return hits
}

describe('translations', () => {
  test('es and en dictionaries have identical keys, non-empty values and matching placeholders', () => {
    const esKeys = Object.keys(es).sort()
    const enKeys = Object.keys(en).sort()
    expect(esKeys).toEqual(enKeys)

    const placeholders = (text: string) => [...text.matchAll(/\{[^{}]+\}/g)].map((m) => m[0]).sort()
    for (const key of esKeys) {
      const k = key as keyof typeof es
      expect(es[k].trim().length, `es.${key}`).toBeGreaterThan(0)
      expect(en[k].trim().length, `en.${key}`).toBeGreaterThan(0)
      expect(placeholders(es[k]), `placeholders.${key}`).toEqual(placeholders(en[k]))
    }
  })

  test('detects browser language and falls back to Spanish', () => {
    expect(detectLanguage(['en-US', 'es'])).toBe('en')
    expect(detectLanguage(['es-MX', 'en'])).toBe('es')
    expect(detectLanguage(['fr-FR', 'de'])).toBe('es')
    expect(detectLanguage([])).toBe('es')
    expect(STORAGE_KEY).toBe('osme.language')
  })

  test('static check catches hardcoded visible text in JSX', () => {
    const bad = findHardcodedTexts('sample.tsx', '<button aria-label="Guardar">Enviar</button>')
    expect(bad).toHaveLength(2)
  })

  test('no component in src/web/src contains hardcoded visible text outside translations', () => {
    const hits = Object.entries(sources).flatMap(([file, code]) => findHardcodedTexts(file, code))
    expect(hits).toEqual([])
  })
})
