// SPDX-License-Identifier: LGPL-3.0-or-later

import { getLanguage } from './messages'

export type FieldType = 'text' | 'long_text' | 'option' | 'datetime' | 'state' | 'account' | 'reference'

/** What a state means at a glance (decision 0032). */
export type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger'

export interface FieldOption {
  value: string
  label: string
  /** Declared by the module; an option without one is neutral. */
  tone?: Tone
}

export interface FieldDescription {
  name: string
  label: string
  type: FieldType
  required: boolean
  readOnly: boolean
  maxLength: number | null
  options: FieldOption[] | null
  default: string | null
  inList: boolean
  /** The states of the document a record cannot be in with this field empty. */
  requiredIn?: string[] | null
  /** False for what a record is never born with: the form to create does not ask for it. */
  inCreate?: boolean
  /** The catalog a reference field points at, by its key. */
  reference?: string | null
}

export interface StateDescription {
  value: string
  label: string
  tone: Tone
  isInitial: boolean
  /** A record in a final state takes no change at all. */
  isFinal: boolean
}

export interface TransitionDescription {
  from: string
  to: string
  /** What the action that makes the transition is called. */
  label: string
}

export interface DocumentSummary {
  key: string
  label: string
  /** The package that declares it: the sidebar groups the documents by it. */
  package: string
  /** What it is called where it is many: its list and the navigation. */
  pluralLabel?: string | null
  /** Its icon, by name in the icon set of the interface. */
  icon?: string | null
  /** A catalog goes under its own title in the navigation of its module. */
  isCatalog?: boolean
}

export interface PackageSummary {
  name: string
  version: string
  label: string
  hasLogo: boolean
}

export interface DocumentDescription extends DocumentSummary {
  /** One line that says what the document is for. */
  description?: string | null
  fields: FieldDescription[]
  states?: StateDescription[] | null
  transitions?: TransitionDescription[] | null
  /** Whether the account that asked may change records of the document, and read their history. */
  canUpdate?: boolean
  canReadHistory?: boolean
  /** Whether its records take comments, and files; and whether the account that asked may add them. */
  comments?: boolean
  attachments?: boolean
  canComment?: boolean
  /** Only of a catalog: how long the name of a value can be and which of its fields says the tone of each. */
  catalog?: { nameMaxLength: number; toneField: string | null } | null
}

/** An account as a record that points at it shows it. The system account has no name of a person. */
export interface AccountReference {
  id: string
  name: string | null
}

/** A value of a catalog as a record that points at it shows it: by name, with its tone when its catalog has one. */
export interface ValueReference {
  id: string
  name: string | null
  tone: string | null
}

/** A value a reference field offers to choose. */
export interface CatalogValue {
  id: string
  name: string
  tone: string | null
  isDefault: boolean
}

/** What is done to a value of a catalog besides editing it. */
export type CatalogAction = 'deactivate' | 'activate' | 'make-default'

// A yes or a no is only what the engine keeps of a value of a catalog: whether it is active and whether it is the default.
export type RecordValue = string | number | boolean | AccountReference | ValueReference | null

/** A record carries the version that was read: a change says it back, so two people do not overwrite each other. */
export type DocumentRecord = { id: string; version: number } & Record<string, RecordValue>

/** A changed field as the server words it: its label and the texts before and after. */
export interface ShownChange {
  field: string
  label: string
  old: string | null
  new: string | null
}

/** One movement of the history of a record. */
export interface HistoryEntry {
  id: string
  occurredAt: string
  action: 'create' | 'update' | 'comment' | 'attach' | 'detach'
  /** The name of whoever made it; null for the system account. */
  by: string | null
  changes: ShownChange[]
}

/** A file of a record or of a comment. Of a removed one only the mark stays: who removed it and when. */
export interface Attachment {
  id: string
  name: string | null
  size: number
  createdAt: string
  by: string | null
  isRemoved: boolean
  removedAt: string | null
  removedBy: string | null
  /** Whether the account that asked may remove it: the interface offers it only then. */
  canRemove: boolean
}

export interface Comment {
  id: string
  createdAt: string
  by: string | null
  /** Null for a comment that is only its files. */
  body: string | null
  isInternal: boolean
  attachments: Attachment[]
}

/** The newest comments of a record, and whether there are older ones that were not delivered. */
export interface Conversation {
  items: Comment[]
  hasMore: boolean
}

export interface NewComment {
  body: string
  internal: boolean
  /** The files left waiting for this comment. */
  attachments: string[]
}

export interface ChangeLogEntry extends HistoryEntry {
  document: { key: string; label: string }
  recordId: string
}

export interface ChangeLogPage {
  entries: ChangeLogEntry[]
  /** What the filter offers: every document of the loaded packages. */
  documents: { key: string; label: string }[]
}

/** What to look at in the change log: a document and two instants, each one optional. */
export interface ChangeLogFilter {
  document?: string
  from?: string
  to?: string
}

export interface FieldError {
  field: string
  code: string
  maxLength?: number | null
  options?: string[] | null
  /** What the rejection is about when the field alone does not say it: permissions, documents or roles. */
  values?: string[] | null
}

export interface Grant {
  key: string
  scope: 'all' | 'own'
}

export interface NamedRole {
  id: string
  name: string
}

export interface SignedIn {
  state: 'signed_in'
  /** Null until the initial setup is done: only the system account is ever inside before it. */
  company: { name: string } | null
  /** What the system account has left to do before anything else: the initial setup. */
  setupRequired: boolean
  /** The system account has no name of a person: the interface names it. */
  account: { id: string; username: string; name: string | null; mustChangePassword: boolean; isSystem: boolean }
  isAdministrator: boolean
  roles: NamedRole[]
  permissions: Grant[]
}

/** Nobody signed in: the sign-in screen says which company is being entered, once there is one. */
export interface SignedOut {
  state: 'signed_out'
  company?: { name: string }
}

/** What the server says of whoever is in front of it; the interface decides its first screen from this. */
export type SessionState = SignedOut | SignedIn

/** An account as the users screen lists it. */
export interface UserAccount {
  id: string
  username: string
  name: string | null
  isActive: boolean
  mustChangePassword: boolean
  isLocked: boolean
  /** The account of the system: it is seen and nothing is done to it. */
  isSystem: boolean
  roles: NamedRole[]
}

/** The name of a person, in its parts. The second surname is optional. */
export interface PersonName {
  given_name: string
  first_surname: string
  second_surname: string
}

export interface NewUser extends PersonName {
  username: string
  password: string
  roles: string[]
}

export interface UserChange {
  roles?: string[]
  is_active?: boolean
  unlock?: true
  password?: string
}

export interface Role {
  id: string
  name: string
  isActive: boolean
  isSystem: boolean
  origin: string | null
  permissions: Grant[]
}

export interface RoleChange {
  name?: string
  permissions?: Grant[]
  is_active?: boolean
}

/** Everything a role can grant, as the loaded packages make it. */
export interface PermissionCatalog {
  core: string[]
  packages: {
    name: string
    label: string
    /** `comment` only where the document takes a conversation: elsewhere there is nothing to grant. */
    /** `readOwn` false where seeing only one's own means nothing: a catalog. */
    documents: { key: string; label: string; read: string; create: string; update: string; history: string; comment?: string | null; readOwn?: boolean }[]
  }[]
}

export interface AccessSettings {
  allowMultipleSessions: boolean
}

export interface SetupForm extends PersonName {
  company_name: string
  username: string
  password: string
}

/** Any answer that is not a success: a rejection from the server, or no usable answer at all. */
export class ApiFailure extends Error {
  readonly code: string
  readonly fields: FieldError[]

  constructor(code: string, fields: FieldError[] = []) {
    super(code)
    this.code = code
    this.fields = fields
  }
}

export const UNREACHABLE = 'unreachable'
/** A change the server never answered: nobody here knows whether it was saved. */
export const TIMED_OUT = 'timed_out'

/** How long an answer is waited for, in milliseconds; a file takes its time to go up (decided in issue #32). */
const ANSWER_LIMIT = 30_000
const UPLOAD_LIMIT = 300_000

/** What to say of a save that points at no field: a permission that is not there, an answer that never came, or that it failed. */
export function notSaved(error: unknown): 'forbidden' | 'saveTimedOut' | 'saveFailed' {
  const code = error instanceof ApiFailure ? error.code : undefined
  return code === 'forbidden' ? 'forbidden' : code === TIMED_OUT ? 'saveTimedOut' : 'saveFailed'
}

/** Fired when the server says the session is gone, or that something else must happen before anything. */
export const SESSION_LOST = 'osme:session-lost'
const sessionCodes = ['unauthenticated', 'setup_required', 'setup_done', 'password_change_required']

let answeredChanges = 0

/** How many requests that may change something were answered, or lost: what was asked for before the last one may tell of before it. */
export const changesSoFar = () => answeredChanges

async function call<T>(url: string, init?: RequestInit): Promise<T> {
  let body: { ok?: unknown; data?: unknown; error?: { code?: unknown; fields?: unknown } | null } | null
  const limit = AbortSignal.timeout(init?.body instanceof FormData ? UPLOAD_LIMIT : ANSWER_LIMIT)
  try {
    const headers = new Headers(init?.headers)
    if (!headers.has('Accept-Language')) headers.set('Accept-Language', getLanguage())
    const response = await fetch(url, { ...init, headers, signal: limit })
    body = await response.json()
  } catch {
    // Reading or removing again does no harm; saving again could do it twice, so that is told apart.
    const maySave = init?.method === 'POST' || init?.method === 'PATCH'
    throw new ApiFailure(limit.aborted && maySave ? TIMED_OUT : UNREACHABLE)
  } finally {
    if (init?.method) answeredChanges += 1
  }
  if (typeof body?.ok !== 'boolean') throw new ApiFailure(UNREACHABLE)
  if (!body.ok) {
    const code = typeof body.error?.code === 'string' ? body.error.code : 'internal'
    const fields = Array.isArray(body.error?.fields) ? (body.error.fields as FieldError[]) : []
    // Whatever screen is open, the application goes back to asking the server where it stands.
    if (sessionCodes.includes(code)) window.dispatchEvent(new Event(SESSION_LOST))
    throw new ApiFailure(code, fields)
  }
  return body.data as T
}

const encode = encodeURIComponent

/** The filters of the change log as the query of its two addresses. */
function changeLogQuery(filter: ChangeLogFilter): string {
  const parts = (['document', 'from', 'to'] as const).flatMap((name) => (filter[name] ? [`${name}=${encode(filter[name])}`] : []))
  return parts.length > 0 ? `?${parts.join('&')}` : ''
}

const json = (method: string, body?: unknown): RequestInit => ({
  method,
  headers: { 'Content-Type': 'application/json' },
  body: body === undefined ? undefined : JSON.stringify(body),
})

export const api = {
  session: () => call<SessionState>('/api/session'),
  setup: (form: SetupForm) => call<SignedIn>('/api/setup', json('POST', form)),
  signIn: (username: string, password: string) => call<SignedIn>('/api/session', json('POST', { username, password })),
  signOut: () => call<SessionState>('/api/session', { method: 'DELETE' }),
  changePassword: (current_password: string, password: string) =>
    call<SignedIn>('/api/session/password', json('POST', { current_password, password })),
  documents: () => call<DocumentSummary[]>('/api/meta'),
  packages: () => call<PackageSummary[]>('/api/packages'),
  users: () => call<UserAccount[]>('/api/users'),
  createUser: (user: NewUser) => call<UserAccount>('/api/users', json('POST', user)),
  updateUser: (id: string, change: UserChange) => call<UserAccount>(`/api/users/${encode(id)}`, json('PATCH', change)),
  assignableRoles: () => call<NamedRole[]>('/api/users/roles'),
  roles: () => call<Role[]>('/api/roles'),
  createRole: (name: string, permissions: Grant[]) => call<Role>('/api/roles', json('POST', { name, permissions })),
  updateRole: (id: string, change: RoleChange) => call<Role>(`/api/roles/${encode(id)}`, json('PATCH', change)),
  permissions: () => call<PermissionCatalog>('/api/permissions'),
  accessSettings: () => call<AccessSettings>('/api/settings/access'),
  setAccessSettings: (allow: boolean) =>
    call<AccessSettings>('/api/settings/access', json('PATCH', { allow_multiple_sessions: allow })),
  describe: (key: string) => call<DocumentDescription>(`/api/meta/${encode(key)}`),
  list: (key: string) => call<DocumentRecord[]>(`/api/docs/${encode(key)}`),
  get: (key: string, id: string) => call<DocumentRecord>(`/api/docs/${encode(key)}/${encode(id)}`),
  create: (key: string, values: Record<string, string>) => call<DocumentRecord>(`/api/docs/${encode(key)}`, json('POST', values)),
  /** Only what changes, with the version that was read. */
  update: (key: string, id: string, changes: Record<string, string | null>, version: number) =>
    call<DocumentRecord>(`/api/docs/${encode(key)}/${encode(id)}`, json('PATCH', { ...changes, version })),
  history: (key: string, id: string) => call<HistoryEntry[]>(`/api/docs/${encode(key)}/${encode(id)}/history`),
  comments: (key: string, id: string) => call<Conversation>(`/api/docs/${encode(key)}/${encode(id)}/comments`),
  comment: (key: string, id: string, comment: NewComment) =>
    call<Comment>(`/api/docs/${encode(key)}/${encode(id)}/comments`, json('POST', comment)),
  attachments: (key: string, id: string) => call<Attachment[]>(`/api/docs/${encode(key)}/${encode(id)}/attachments`),
  /** The files whoever asks left waiting for a comment in that record: nobody else is told of them. */
  waitingAttachments: (key: string, id: string) =>
    call<Attachment[]>(`/api/docs/${encode(key)}/${encode(id)}/attachments?pending=true`),
  /** One file per request. Waiting, it is of nobody but whoever left it until a comment takes it. */
  attach: (key: string, id: string, file: File, waiting: boolean) => {
    const form = new FormData()
    form.append('file', file)
    return call<Attachment>(`/api/docs/${encode(key)}/${encode(id)}/attachments${waiting ? '?pending=true' : ''}`, { method: 'POST', body: form })
  },
  detach: (key: string, id: string, attachment: string) =>
    call<{ id: string }>(`/api/docs/${encode(key)}/${encode(id)}/attachments/${encode(attachment)}`, { method: 'DELETE' }),
  /** Where a file is downloaded from: always a file to save, never a page. */
  attachmentUrl: (key: string, id: string, attachment: string) =>
    `/api/docs/${encode(key)}/${encode(id)}/attachments/${encode(attachment)}`,
  /** The accounts a field accepts, for whoever can change the document. */
  fieldAccounts: (key: string, field: string) =>
    call<AccountReference[]>(`/api/docs/${encode(key)}/fields/${encode(field)}/accounts`),
  /** The active values of the catalog a field points at, in its order, for whoever can create or change the document. */
  fieldValues: (key: string, field: string) =>
    call<CatalogValue[]>(`/api/docs/${encode(key)}/fields/${encode(field)}/values`),
  /** Turns a value of a catalog off or on, or makes it the default, with the version that was read. */
  catalogAct: (key: string, id: string, action: CatalogAction, version: number) =>
    call<DocumentRecord>(`/api/docs/${encode(key)}/${encode(id)}/${action}`, json('POST', { version })),
  /** Moves a value of a catalog one place, with the version that was read. */
  catalogMove: (key: string, id: string, direction: 'up' | 'down', version: number) =>
    call<DocumentRecord>(`/api/docs/${encode(key)}/${encode(id)}/move`, json('POST', { version, direction })),
  changeLog: (filter: ChangeLogFilter) => call<ChangeLogPage>(`/api/change-log${changeLogQuery(filter)}`),
  /** Where the file of what the filters show is downloaded from: the formatted workbook, or the plain CSV. */
  changeLogExportUrl: (filter: ChangeLogFilter, format: 'xlsx' | 'csv') => {
    const query = changeLogQuery(filter)
    const tz = Intl.DateTimeFormat().resolvedOptions().timeZone
    const extra = `lang=${encodeURIComponent(getLanguage())}${tz ? `&tz=${encodeURIComponent(tz)}` : ''}`
    return `/api/change-log/export${format === 'xlsx' ? '.xlsx' : ''}${query ? `${query}&${extra}` : `?${extra}`}`
  },
}
