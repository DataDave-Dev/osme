// SPDX-License-Identifier: LGPL-3.0-or-later
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { expect, test } from 'vitest'
import { DateField } from './date-picker'
import { LanguageProvider, setLanguage, t, useLanguage } from './messages'
import { formatDateTime } from './records'

function Inner({ initial }: { initial: string }) {
  const [value, setValue] = useState(initial)
  const { changeLanguage } = useLanguage()
  return (
    <>
      <DateField id="test-date" label={t('filterFrom')} value={value} onChange={setValue} />
      <output data-testid="iso-value">{value}</output>
      <button type="button" onClick={() => changeLanguage('en')}>
        EN
      </button>
      <button type="button" onClick={() => changeLanguage('es')}>
        ES
      </button>
    </>
  )
}

function Harness({ initial = '' }: { initial?: string }) {
  return (
    <LanguageProvider>
      <Inner initial={initial} />
    </LanguageProvider>
  )
}

test('formatDateTime follows the active language', () => {
  const instant = '2026-12-11T16:03:00Z'
  setLanguage('es')
  const esText = formatDateTime(instant)
  setLanguage('en')
  const enText = formatDateTime(instant)
  expect(enText).not.toBe(esText)
  expect(enText).toMatch(/Dec/)
})

test('DateField switches input format and calendar labels between Spanish and English', async () => {
  setLanguage('es')
  render(<Harness initial="2026-12-11" />)

  const input = screen.getByRole('textbox', { name: 'Desde' })
  expect(input).toHaveValue('11/12/2026')

  await userEvent.click(screen.getByRole('button', { name: 'Abrir calendario de Desde' }))
  const dialogEs = screen.getByRole('dialog', { name: 'Desde' })
  expect(within(dialogEs).getByRole('button', { name: 'Hoy' })).toBeInTheDocument()
  expect(within(dialogEs).getByRole('button', { name: 'Limpiar' })).toBeInTheDocument()

  await userEvent.keyboard('{Escape}')
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

  await userEvent.click(screen.getByRole('button', { name: 'EN' }))
  expect(screen.getByRole('textbox', { name: 'From' })).toHaveValue('12/11/2026')

  await userEvent.click(screen.getByRole('button', { name: 'Open calendar for From' }))
  const dialogEn = screen.getByRole('dialog', { name: 'From' })
  expect(within(dialogEn).getByRole('button', { name: 'Today' })).toBeInTheDocument()
  expect(within(dialogEn).getByRole('button', { name: 'Clear' })).toBeInTheDocument()

  await userEvent.click(within(dialogEn).getByRole('button', { name: '15' }))
  expect(screen.getByTestId('iso-value')).toHaveTextContent('2026-12-15')
  expect(screen.getByRole('textbox', { name: 'From' })).toHaveValue('12/15/2026')
})
