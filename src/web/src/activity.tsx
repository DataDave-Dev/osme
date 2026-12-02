// SPDX-License-Identifier: LGPL-3.0-or-later
import { Lock, MessageSquare, Paperclip, Pencil, Plus } from 'lucide-react'
import type { Comment, HistoryEntry } from './api'
import { Files, type FilesOf } from './conversation'
import { nameOf, t } from './messages'
import { changeText, formatDateTime } from './records'
import { Tag } from './ui'

const MARKS = { create: Plus, update: Pencil, comment: MessageSquare, attach: Paperclip, detach: Paperclip }

/**
 * The "Actividad" piece of the interface guide: a timeline with one movement per creation or
 * change and one box per comment, mixed by date and newest first, saying who, when and what.
 * The icons say nothing a reader does not hear in words.
 */
export function Activity({ entries, comments = [], files }: { entries: HistoryEntry[]; comments?: Comment[]; files?: FilesOf }) {
  const lines = [
    // The box of a comment stands for its movement of the change log (change 0-3-3, decision 25).
    ...entries.filter((entry) => entry.action !== 'comment').map((entry) => ({ at: entry.occurredAt, entry, comment: null })),
    ...comments.map((comment) => ({ at: comment.createdAt, entry: null, comment })),
  ].sort((a, b) => Date.parse(b.at) - Date.parse(a.at))

  return (
    <ol className="activity">
      {lines.map(({ entry, comment }) =>
        comment ? (
          <li key={comment.id} className={comment.isInternal ? 'comment internal' : 'comment'}>
            <Mark action="comment" />
            <div className="activity-body">
              <Head by={comment.by} action="comment" at={comment.createdAt}>
                {comment.isInternal && (
                  <Tag tone="warning" icon={<Lock aria-hidden="true" size={13} />}>
                    {t('internalNote')}
                  </Tag>
                )}
              </Head>
              {/* As text, whatever it holds: nothing written is ever drawn as markup nor as a link. */}
              {comment.body && <p className="comment-text">{comment.body}</p>}
              {files && comment.attachments.length > 0 && <Files files={comment.attachments} {...files} />}
            </div>
          </li>
        ) : (
          entry && (
            <li key={entry.id}>
              <Mark action={entry.action} />
              <div className="activity-body">
                <Head by={entry.by} action={entry.action} at={entry.occurredAt} />
                {entry.changes.length > 0 && (
                  <ul className="activity-changes">
                    {entry.changes.map((change) => (
                      <li key={change.field}>{changeText(change, entry.action)}</li>
                    ))}
                  </ul>
                )}
              </div>
            </li>
          )
        ),
      )}
    </ol>
  )
}

function Mark({ action }: { action: HistoryEntry['action'] }) {
  const Icon = MARKS[action]
  return (
    <span className={`activity-mark ${action}`} aria-hidden="true">
      <Icon aria-hidden="true" size={action === 'create' ? 15 : 14} />
    </span>
  )
}

function Head({ by, action, at, children }: { by: string | null; action: HistoryEntry['action']; at: string; children?: React.ReactNode }) {
  return (
    <p className="activity-head">
      <strong>{nameOf({ name: by })}</strong>
      <span className="activity-action">{t(`history.${action}`)}</span>
      {children}
      <time dateTime={at}>{formatDateTime(at)}</time>
    </p>
  )
}
