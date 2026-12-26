// SPDX-License-Identifier: LGPL-3.0-or-later
import { spawnSync } from 'node:child_process'
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { expect, onTestFinished, test } from 'vitest'

/** What `pnpm lint` says of a screen, with the rules of the project. */
function lint(code: string) {
  const folder = mkdtempSync(join(tmpdir(), 'osme-lint-'))
  onTestFinished(() => rmSync(folder, { recursive: true }))
  const file = join(folder, 'sample.tsx')
  writeFileSync(file, code)
  const { status, stdout } = spawnSync('node_modules/.bin/oxlint', ['-c', '.oxlintrc.json', '--format=default', file], { encoding: 'utf8' })
  return { status, stdout }
}

// The other half of the check of fixed texts, attributes and conditions, is in src/translations.test.tsx.
test('a fixed text between tags does not pass the lint, which points at the screen and the text', () => {
  const { status, stdout } = lint("export const Lead = () => <p>Hola a todos</p>\nexport const Name = () => <p>{'Buenas'}</p>\n")

  expect(status).toBe(1)
  expect(stdout).toContain('jsx-no-literals')
  expect(stdout).toContain('sample.tsx')
  expect(stdout).toContain('Hola a todos')
  expect(stdout).toContain('Buenas')
})

test('a screen worded by its keys passes the lint', () => {
  expect(lint("import { t } from './messages'\n\nexport const Lead = () => <p>{t('lead')}:</p>\n").status).toBe(0)
})
