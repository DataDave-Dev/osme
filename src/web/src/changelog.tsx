// SPDX-License-Identifier: LGPL-3.0-or-later
import { Download, FileSpreadsheet, ScrollText } from 'lucide-react'
import { useState } from 'react'
import { api, type ChangeLogFilter, type ChangeLogPage } from './api'
import { DateField } from './date-picker'
import { t, type MessageKey } from './messages'
import { recordPath } from './paths'
import { changeText, formatDateTime } from './records'
import { Loaded } from './screens'
import { can, useAccount, VIEW } from './session'
import { ScreenHeader } from './shell'
import { EmptyState } from './ui'
import { useLoad } from './useLoad'

/** How many changes the server shows at most: with that many, there may be more behind. */
const VIEW_LIMIT = 100

const COLUMNS: MessageKey[] = ['log.date', 'log.account', 'log.document', 'log.record', 'log.action', 'log.changes']

/** The start of a day written as yyyy-mm-dd, in the time of whoever looks, `days` later; nothing when it is not a day. */
function startOfDay(day: string, days = 0): string | undefined {
  const [year, month, date] = day.split('-').map(Number)
  if (!year || !month || !date) return undefined
  const instant = new Date(year, month - 1, date + days)
  return Number.isNaN(instant.getTime()) ? undefined : instant.toISOString()
}

/**
 * The change log of the installation: who changed what and when, in every document, whether
 * this account can read it or not (change 0-3-1, decision 8). Exporting has its own permission.
 */
export function ChangeLogScreen() {
  const account = useAccount()
  const [document, setDocument] = useState('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  // Whole days: from the start of the first one to the start of the day after the last.
  const filter: ChangeLogFilter = { document: document || undefined, from: startOfDay(from), to: startOfDay(to, 1) }
  const load = useLoad(`change-log/${filter.document ?? ''}/${filter.from ?? ''}/${filter.to ?? ''}`, () => api.changeLog(filter))

  // The documents the filter offers stay in place while another answer is on its way.
  const [documents, setDocuments] = useState<ChangeLogPage['documents']>([])
  if (load.state.status === 'ready' && load.state.data.documents !== documents) setDocuments(load.state.data.documents)

  return (
    <>
      <ScreenHeader icon={<ScrollText aria-hidden="true" size={22} />} title={t('changeLog')} lead={t('changeLogLead')}>
        {can(account, VIEW.changeLogExport) && (
          <>
            <a className="button" href={api.changeLogExportUrl(filter, 'csv')} download>
              <Download aria-hidden="true" size={17} />
              {t('exportCsv')}
            </a>
            <a className="button primary" href={api.changeLogExportUrl(filter, 'xlsx')} download>
              <FileSpreadsheet aria-hidden="true" size={17} />
              {t('exportXlsx')}
            </a>
          </>
        )}
      </ScreenHeader>

      <div className="filters panel">
        <div className="field">
          <label htmlFor="log-document">{t('filterDocument')}</label>
          <select id="log-document" value={document} onChange={(event) => setDocument(event.target.value)}>
            <option value="">{t('allDocuments')}</option>
            {documents.map((known) => (
              <option key={known.key} value={known.key}>
                {known.label}
              </option>
            ))}
          </select>
        </div>
        <DateField id="log-from" label={t('filterFrom')} value={from} max={to || undefined} onChange={setFrom} />
        <DateField id="log-to" label={t('filterTo')} value={to} min={from || undefined} onChange={setTo} />
      </div>

      <Loaded load={load}>
        {({ entries }) =>
          entries.length === 0 ? (
            <EmptyState icon={<ScrollText aria-hidden="true" size={26} />} title={t('changeLogEmpty')} />
          ) : (
            <>
              <div className="panel table-scroll">
                <table>
                  <thead>
                    <tr>
                      {COLUMNS.map((column) => (
                        <th key={column} scope="col">
                          {t(column)}
                        </th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {entries.map((entry) => (
                      <tr key={entry.id}>
                        <td>
                          <time dateTime={entry.occurredAt}>{formatDateTime(entry.occurredAt)}</time>
                        </td>
                        <td data-label={t('log.account')}>{entry.by ?? t('nothing')}</td>
                        <td data-label={t('log.document')}>{entry.document.label}</td>
                        <td data-label={t('log.record')}>
                          {/* The identifier is long and starts with the time it was made: its end tells records apart, and the link leads to it. */}
                          <a
                            className="record-id"
                            href={recordPath(entry.document.key, entry.recordId)}
                            title={entry.recordId}
                            aria-label={`${entry.document.label} ${entry.recordId}`}
                          >
                            {entry.recordId.slice(-8)}
                          </a>
                        </td>
                        <td data-label={t('log.action')}>{t(`history.${entry.action}`)}</td>
                        <td className="log-changes" data-label={t('log.changes')}>
                          {entry.changes.map((change) => (
                            <span key={change.field}>{changeText(change, entry.action)}</span>
                          ))}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              {entries.length >= VIEW_LIMIT && <p className="hint">{t('changeLogLimit', { n: VIEW_LIMIT })}</p>}
            </>
          )
        }
      </Loaded>
    </>
  )
}
