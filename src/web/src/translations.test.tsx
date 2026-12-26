// SPDX-License-Identifier: LGPL-3.0-or-later
import { describe, expect, test } from 'vitest'
import { en } from './locales/en'
import { es } from './locales/es'
import { detectLanguage, STORAGE_KEY } from './messages'

const sources: Record<string, string> = import.meta.glob(
  ['./**/*.{ts,tsx}', '!./**/*.test.{ts,tsx}', '!./locales/*.ts'],
  { query: '?raw', import: 'default', eager: true },
)

// The text between tags is held by the lint (react/jsx-no-literals in .oxlintrc.json). Here goes what
// that rule does not see: attributes a person reads or hears, and texts chosen inside an expression.
const READ = 'aria-label|placeholder|title|alt|label|hint|lead'
const LITERAL = String.raw`'[^'\n]*'|"[^"\n]*"|\u0060[^\u0060]*\u0060`

/** The code without the calls that word a text by its key, whose arguments are keys and not texts. */
function withoutWording(code: string): string {
  const call = /\b(?:t|named|wordsOf)\(/.exec(code)
  if (!call) return code
  let end = call.index + call[0].length
  for (let depth = 1; depth > 0 && end < code.length; end++) depth += code[end] === '(' ? 1 : code[end] === ')' ? -1 : 0
  return withoutWording(code.slice(0, call.index) + code.slice(end))
}

/** The fixed texts of a screen, each as "file: where "text"". */
function findHardcodedTexts(fileName: string, code: string): string[] {
  if (!fileName.endsWith('.tsx')) return []
  const cleaned = withoutWording(code.replace(/\/\*[\s\S]*?\*\//g, '').replace(/(^|[^:])\/\/.*$/gm, '$1')).replace(/\$\{[^{}]*\}/g, '')
  const hits: string[] = []
  const add = (where: string, literal: string) => {
    if (/\p{L}/u.test(literal)) hits.push(`${fileName}: ${where} "${literal.slice(1, -1).trim()}"`)
  }

  for (const [, name, value] of cleaned.matchAll(new RegExp(`(?<![\\w-])(${READ})=(${LITERAL}|\\{[^{}]*\\})`, 'g')))
    for (const [literal] of value.matchAll(new RegExp(LITERAL, 'g'))) add(name, literal)

  // What is drawn when a condition holds: after ?, :, &&, || or ??, and never what a condition compares with.
  for (const [, expression] of cleaned.matchAll(/(?<!=)[>}]\s*\{([^{}]*)\}/g))
    for (const [, literal] of expression.matchAll(new RegExp(`(?:[?:]|&&|\\|\\|)\\s*(${LITERAL})`, 'g'))) add('text', literal)

  return hits
}

/** The keys one dictionary lacks, has empty or fills with other values, each as "language.key". */
function problemsOf(dictionaries: Record<string, Record<string, string>>): string[] {
  const keys = new Set(Object.values(dictionaries).flatMap(Object.keys))
  const holes = (text: string) => [...text.matchAll(/\{\w+\}/g)].map(([hole]) => hole).sort().join()
  const [[, first]] = Object.entries(dictionaries)
  return Object.entries(dictionaries).flatMap(([language, texts]) =>
    [...keys].filter((key) => !texts[key]?.trim() || holes(texts[key]) !== holes(first[key] ?? texts[key])).map((key) => `${language}.${key}`),
  )
}

describe('translations', () => {
  test('es and en dictionaries have identical keys, non-empty values and matching placeholders', () => {
    expect(problemsOf({ es, en })).toEqual([])
  })

  test('a text without translation is named with its language and its key', () => {
    const spanish = { save: 'Guardar', empty: 'Nada', count: '{n} cambios' }
    expect(problemsOf({ es: spanish, en: { empty: ' ', count: '{total} changes' } })).toEqual(['en.save', 'en.empty', 'en.count'])
    expect(problemsOf({ es: { save: 'Guardar' }, en: { save: 'Save', extra: 'Extra' } })).toEqual(['es.extra'])
  })

  test('detects browser language and falls back to Spanish', () => {
    expect(detectLanguage(['en-US', 'es'])).toBe('en')
    expect(detectLanguage(['es-MX', 'en'])).toBe('es')
    expect(detectLanguage(['fr-FR', 'de'])).toBe('es')
    expect(detectLanguage([])).toBe('es')
    expect(STORAGE_KEY).toBe('osme.language')
  })

  test('a fixed text is named with its screen, wherever a person would read or hear it', () => {
    const texts = (code: string) => findHardcodedTexts('sample.tsx', code)
    expect(texts('<button aria-label="Guardar" />')).toEqual(['sample.tsx: aria-label "Guardar"'])
    expect(texts("<img alt={'Logo de la empresa'} />")).toEqual(['sample.tsx: alt "Logo de la empresa"'])
    expect(texts('<img alt={`Logo de ${name}`} />')).toEqual(['sample.tsx: alt "Logo de"'])
    expect(texts("<a title={open ? 'Cerrar' : t('open')} />")).toEqual(['sample.tsx: title "Cerrar"'])
    expect(texts('<TextField label="Nombre" />')).toEqual(['sample.tsx: label "Nombre"'])
    expect(texts("<p>{saved ? 'Guardado' : 'Pendiente'}</p>")).toEqual(['sample.tsx: text "Guardado"', 'sample.tsx: text "Pendiente"'])
    expect(texts("<p>{done && 'Listo'}</p>")).toEqual(['sample.tsx: text "Listo"'])
  })

  test('what is worded by its key, or is read by nobody, is no fixed text', () => {
    const code = "<p className={open ? 'open' : 'closed'} aria-label={t(open ? 'hideSidebar' : 'showSidebar')}>{state === 'draft' ? t(`state.${state}`) : name}</p>"
    expect(findHardcodedTexts('sample.tsx', code)).toEqual([])
  })

  test('no component in src/web/src contains hardcoded visible text outside translations', () => {
    const hits = Object.entries(sources).flatMap(([file, code]) => findHardcodedTexts(file, code))
    expect(hits).toEqual([])
  })
})
