// SPDX-License-Identifier: LGPL-3.0-or-later
import { fireEvent, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { expect, test, vi } from 'vitest'
import { DateField } from './date-picker'
import { LanguageProvider, setLanguage, t, useLanguage } from './messages'
import { formatDateTime } from './records'

function Inner({ initial, min, max }: { initial: string; min?: string; max?: string }) {
  const [value, setValue] = useState(initial)
  const { changeLanguage } = useLanguage()
  return (
    <>
      <DateField id="test-date" label={t('filterFrom')} value={value} min={min} max={max} onChange={setValue} />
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

function Harness({ initial = '', ...limits }: { initial?: string; min?: string; max?: string }) {
  return (
    <LanguageProvider>
      <Inner initial={initial} {...limits} />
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

  await userEvent.click(within(dialogEn).getByRole('button', { name: 'Tuesday, December 15, 2026' }))
  expect(screen.getByTestId('iso-value')).toHaveTextContent('2026-12-15')
  expect(screen.getByRole('textbox', { name: 'From' })).toHaveValue('12/15/2026')
})

const box = () => screen.getByRole('textbox', { name: 'Desde' })
const opener = () => screen.getByRole('button', { name: 'Abrir calendario de Desde' })
const chosen = () => screen.getByTestId('iso-value')
const day = (name: string) => screen.getByRole('button', { name })

test('the calendar is used from the keyboard: it takes the cursor, the arrows move it and Enter chooses', async () => {
  render(<Harness initial="2026-12-11" />)
  opener().focus()
  await userEvent.keyboard('{Enter}')

  // Each day says its whole date, and the chosen one that it is.
  expect(day('viernes, 11 de diciembre de 2026')).toHaveFocus()
  expect(day('viernes, 11 de diciembre de 2026')).toHaveAttribute('aria-pressed', 'true')
  expect(day('sábado, 12 de diciembre de 2026')).toHaveAttribute('aria-pressed', 'false')

  await userEvent.keyboard('{ArrowRight}{ArrowDown}')
  expect(day('sábado, 19 de diciembre de 2026')).toHaveFocus()
  await userEvent.keyboard('{ArrowLeft}{ArrowUp}')
  expect(day('viernes, 11 de diciembre de 2026')).toHaveFocus()
  await userEvent.keyboard('{Home}')
  expect(day('lunes, 7 de diciembre de 2026')).toHaveFocus()
  await userEvent.keyboard('{End}')
  expect(day('domingo, 13 de diciembre de 2026')).toHaveFocus()
  // Past the end of the month it goes on in the next one.
  await userEvent.keyboard('{PageDown}{ArrowDown}{ArrowDown}{ArrowDown}')
  expect(day('miércoles, 3 de febrero de 2027')).toHaveFocus()
  await userEvent.keyboard('{PageUp}')
  expect(day('domingo, 3 de enero de 2027')).toHaveFocus()

  await userEvent.keyboard('{Enter}')
  expect(chosen()).toHaveTextContent('2027-01-03')
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  expect(opener()).toHaveFocus()
})

test('a month later than a 31 stays in the month that follows', async () => {
  render(<Harness initial="2027-01-31" />)
  await userEvent.click(opener())
  await userEvent.keyboard('{PageDown}')
  expect(day('domingo, 28 de febrero de 2027')).toHaveFocus()
})

test('only one day is in the way of the Tab key, and closing gives the cursor back', async () => {
  render(<Harness initial="2026-12-11" />)
  await userEvent.click(opener())
  const grid = screen.getByRole('group', { name: 'diciembre de 2026' })
  expect(within(grid).getAllByRole('button').filter((one) => one.tabIndex === 0)).toEqual([day('viernes, 11 de diciembre de 2026')])

  await userEvent.keyboard('{Escape}')
  expect(opener()).toHaveFocus()

  await userEvent.click(opener())
  await userEvent.click(screen.getByRole('button', { name: 'Limpiar' }))
  expect(chosen()).toHaveTextContent('')
  expect(opener()).toHaveFocus()

  // Going on with Tab leaves the calendar, which does not stay open behind.
  await userEvent.click(opener())
  await userEvent.tab()
  await userEvent.tab()
  expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
})

test('the arrows stop at the first and the last day that can be chosen', async () => {
  render(<Harness initial="2026-12-11" min="2026-12-10" max="2026-12-14" />)
  await userEvent.click(opener())
  await userEvent.keyboard('{ArrowUp}')
  expect(day('jueves, 10 de diciembre de 2026')).toHaveFocus()
  await userEvent.keyboard('{PageDown}')
  expect(day('lunes, 14 de diciembre de 2026')).toHaveFocus()
  // A month with nothing to choose has nowhere to put the cursor, and nothing breaks.
  await userEvent.click(screen.getByRole('button', { name: 'Mes siguiente' }))
  expect(screen.getByRole('group', { name: 'enero de 2027' })).toBeInTheDocument()
})

test('a date that does not exist is told and not erased, and is no longer the one that filters', async () => {
  render(<Harness initial="2026-12-11" />)
  await userEvent.clear(box())
  await userEvent.type(box(), '31/02/2026')
  expect(box()).not.toHaveAttribute('aria-invalid')
  await userEvent.tab()

  expect(box()).toHaveValue('31/02/2026')
  expect(box()).toHaveAttribute('aria-invalid', 'true')
  expect(box()).toHaveAccessibleDescription('Esa fecha no existe. Escríbela como dd/mm/aaaa.')
  expect(chosen()).toHaveTextContent('')

  // In the other language the reason is said in it, and a right one ends it.
  await userEvent.click(screen.getByRole('button', { name: 'EN' }))
  const from = screen.getByRole('textbox', { name: 'From' })
  expect(from).toHaveAccessibleDescription('That date does not exist. Type it as mm/dd/yyyy.')
  await userEvent.clear(from)
  await userEvent.type(from, '02/28/2026')
  await userEvent.tab()
  expect(from).not.toHaveAttribute('aria-invalid')
  expect(chosen()).toHaveTextContent('2026-02-28')
})

test('a date out of range says which ones can be chosen, and counts as soon as it fits', async () => {
  const { rerender } = render(<Harness min="2026-12-10" />)
  await userEvent.type(box(), '05/12/2026')
  await userEvent.tab()
  expect(box()).toHaveValue('05/12/2026')
  expect(box()).toHaveAccessibleDescription('Elige una fecha del 10/12/2026 en adelante.')
  expect(chosen()).toHaveTextContent('')

  rerender(<Harness min="2026-12-01" />)
  expect(box()).not.toHaveAttribute('aria-invalid')
  expect(chosen()).toHaveTextContent('2026-12-05')

  rerender(<Harness max="2026-12-20" />)
  await userEvent.clear(box())
  await userEvent.type(box(), '21/12/2026')
  await userEvent.tab()
  expect(box()).toHaveValue('21/12/2026')
  expect(box()).toHaveAccessibleDescription('Elige una fecha hasta el 20/12/2026.')
  expect(chosen()).toHaveTextContent('')
})

test('what is no date in a language and is one in the other counts when it changes to that one', async () => {
  render(<Harness />)
  await userEvent.type(box(), '12/31/2026')
  await userEvent.tab()
  expect(box()).toHaveAttribute('aria-invalid', 'true')

  await userEvent.click(screen.getByRole('button', { name: 'EN' }))
  expect(screen.getByRole('textbox', { name: 'From' })).not.toHaveAttribute('aria-invalid')
  expect(screen.getByRole('textbox', { name: 'From' })).toHaveValue('12/31/2026')
  expect(chosen()).toHaveTextContent('2026-12-31')

  // And it goes on being that date in both.
  await userEvent.click(screen.getByRole('button', { name: 'ES' }))
  expect(box()).toHaveValue('31/12/2026')
  expect(box()).not.toHaveAttribute('aria-invalid')
})

test('a date that is wrong is cleared from the calendar', async () => {
  render(<Harness />)
  await userEvent.click(opener())
  expect(screen.getByRole('button', { name: 'Limpiar' })).toBeDisabled()
  await userEvent.click(opener())
  await userEvent.type(box(), '31/02/2026')
  await userEvent.click(opener())

  await userEvent.click(screen.getByRole('button', { name: 'Limpiar' }))

  expect(box()).toHaveValue('')
  expect(box()).not.toHaveAttribute('aria-invalid')
})

test('the calendar opens to the other side when it would not fit', async () => {
  render(<Harness initial="2026-12-11" />)
  const measured = vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect')
  measured.mockReturnValue({ left: 600, right: 868, top: 0, bottom: 0, width: 268, height: 300, x: 600, y: 0, toJSON: () => '' })
  // What is left of a window of 880 with its scroll bar.
  vi.stubGlobal('innerWidth', 880)
  const seen = vi.spyOn(document.documentElement, 'clientWidth', 'get').mockReturnValue(865)
  await userEvent.click(opener())
  expect(screen.getByRole('dialog')).toHaveClass('end')

  await userEvent.click(opener())
  seen.mockReturnValue(1200)
  fireEvent.click(opener())
  expect(screen.getByRole('dialog')).not.toHaveClass('end')
  measured.mockRestore()
  seen.mockRestore()
  vi.unstubAllGlobals()
})

test('the last year written with four figures does not break the calendar', async () => {
  render(<Harness initial="9999-12-31" />)
  await userEvent.click(opener())
  await userEvent.keyboard('{PageDown}{ArrowDown}')
  expect(day('viernes, 31 de diciembre de 9999')).toHaveFocus()
  await userEvent.click(screen.getByRole('button', { name: 'Mes siguiente' }))
  expect(screen.getByRole('group', { name: 'diciembre de 9999' })).toBeInTheDocument()
})
