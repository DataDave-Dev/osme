// SPDX-License-Identifier: LGPL-3.0-or-later
import { ArrowLeft, CircleCheck, CircleOff, Plus, ShieldCheck } from 'lucide-react'
import { useState } from 'react'
import { api, ApiFailure, type FieldError, type Grant, notSaved, type PermissionCatalog, type Role } from './api'
import { FormProblem, TextField } from './forms'
import { describeError, type MessageKey, named, type Said, t } from './messages'
import { NEW_ROLE_PATH, rolePath, ROLES_PATH } from './paths'
import { holdBack, standingProblem } from './required'
import { Loaded } from './screens'
import { VIEW } from './session'
import { ScreenHeader } from './shell'
import { Notice, ScreenMessage, Tag } from './ui'
import { rebased, useLoad, useLoaded } from './useLoad'

const USERS_VIEW = VIEW.users
const CHANGE_LOG_VIEW = VIEW.changeLog
const EXPORT = VIEW.changeLogExport

const originOf = (role: Role): MessageKey => (role.isSystem ? 'origin.system' : role.origin ? 'origin.factory' : 'origin.own')

/** What a role grants, in one line, worded from the catalog the server delivers. */
function summaryOf(role: Role, catalog: PermissionCatalog): string {
  if (role.isSystem) return t('grantsEverything')
  const scope = (key: string) => role.permissions.find((permission) => permission.key === key)?.scope
  const parts: string[] = []
  for (const document of catalog.packages.flatMap((module) => module.documents)) {
    const see = scope(document.read)
    if (!see) continue
    const actions = [`${t('see')}: ${t(see === 'all' ? 'see.all' : 'see.own')}`]
    if (scope(document.create)) actions.push(t('createPermission'))
    parts.push(`${document.label} (${actions.join(', ')})`)
  }
  for (const view of catalog.core) if (scope(view)) parts.push(named('view', view))
  return parts.length > 0 ? parts.join(' · ') : t('grantsNothing')
}

/** The roles. Creating and opening one lead to another screen. */
export function RolesScreen() {
  const load = useLoad('roles', () => Promise.all([api.roles(), api.permissions()]))

  return (
    <>
      <ScreenHeader icon={<ShieldCheck aria-hidden="true" size={22} />} title={t('roles')}>
        <a className="button primary" href={NEW_ROLE_PATH}>
          <Plus aria-hidden="true" size={17} />
          {t('newRole')}
        </a>
      </ScreenHeader>
      <Loaded load={load}>
        {([roles, catalog]) => (
          <div className="panel table-scroll">
            <table>
              <thead>
                <tr>
                  <th scope="col">{t('roleName')}</th>
                  <th scope="col">{t('origin')}</th>
                  <th scope="col">{t('state')}</th>
                  <th scope="col">{t('grants')}</th>
                </tr>
              </thead>
              <tbody>
                {roles.map((role) => (
                  <tr key={role.id}>
                    <td>
                      <a href={rolePath(role.id)}>{named('role', role.name)}</a>
                    </td>
                    <td data-label={t('origin')}>{t(originOf(role))}</td>
                    <td data-label={t('state')}>
                      {role.isActive ? (
                        <Tag tone="success" icon={<CircleCheck aria-hidden="true" size={14} />}>
                          {t('roleState.active')}
                        </Tag>
                      ) : (
                        <Tag icon={<CircleOff aria-hidden="true" size={14} />}>{t('roleState.inactive')}</Tag>
                      )}
                    </td>
                    <td className="muted" data-label={t('grants')}>
                      {summaryOf(role, catalog)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Loaded>
    </>
  )
}

/** One role, or a new one when there is no id: its name and what it grants. */
export function RoleScreen({ id }: { id: string | null }) {
  const load = useLoad(`role/${id ?? 'new'}`, () => Promise.all([api.roles(), api.permissions()]))
  return (
    <Loaded load={load}>
      {([roles, catalog]) => {
        const role = id === null ? null : roles.find((candidate) => candidate.id === id)
        if (role === undefined) return <ScreenMessage tone="warning" role="alert"><p>{t('notFound')}</p></ScreenMessage>
        return <RoleForm key={role?.id ?? 'new'} initial={role} catalog={catalog} />
      }}
    </Loaded>
  )
}

type See = 'none' | 'own' | 'all'

function RoleForm({ initial, catalog }: { initial: Role | null; catalog: PermissionCatalog }) {
  const [name, setName] = useState(initial?.name ?? '')
  const [granted, setGranted] = useState<Grant[]>(initial?.permissions ?? [])
  // A name nobody is changing follows the language; one being typed stays. So with each permission.
  const [role, setRole] = useLoaded(initial, (next, before) => {
    if (name === before?.name) setName(next?.name ?? '')
    setGranted(rebased(granted, before?.permissions ?? [], next?.permissions ?? [], (permission) => permission.key))
  })
  const [errors, setErrors] = useState<FieldError[]>([])
  const [problem, setProblem] = useState<Said>('')
  const [said, setSaid] = useState<Said>('')
  const [sending, setSending] = useState(false)
  const [asking, setAsking] = useState(false)

  const scopeOf = (key: string) => granted.find((permission) => permission.key === key)?.scope
  const without = (keys: string[]) => granted.filter((permission) => !keys.includes(permission.key))

  function setSee(read: string, needSeeing: string[], see: See) {
    // Without seeing there is no creating, changing nor reading the history: taking the first away takes the rest.
    if (see === 'none') setGranted(without([read, ...needSeeing]))
    else setGranted([...without([read]), { key: read, scope: see }])
  }

  function setAction(read: string, action: string, on: boolean, ownOnly = true) {
    if (!on) return setGranted(without([action]))
    // Doing something to a document requires seeing it, at least one's own records: marking it marks that too.
    // The values of a catalog are of nobody: there, seeing is seeing all of them.
    const seeing: Grant[] = scopeOf(read) ? [] : [{ key: read, scope: ownOnly ? 'own' : 'all' }]
    setGranted([...without([action]), ...seeing, { key: action, scope: 'all' }])
  }

  function setView(view: string, on: boolean) {
    // Exporting the change log requires its view: marking the export marks the view, and without the view there is no export.
    if (!on) return setGranted(without(view === CHANGE_LOG_VIEW ? [view, EXPORT] : [view]))
    const marked = view === EXPORT ? [CHANGE_LOG_VIEW, EXPORT] : [view]
    setGranted([...without(marked), ...marked.map((key): Grant => ({ key, scope: 'all' }))])
  }

  async function send(action: () => Promise<Role>, after?: (saved: Role) => void) {
    if (sending) return
    setSending(true)
    setErrors([])
    setProblem('')
    setSaid('')
    try {
      const saved = await action()
      setRole(saved)
      setName(saved.name)
      setGranted(saved.permissions)
      setAsking(false)
      setSaid('done')
      after?.(saved)
    } catch (error) {
      const failure = error instanceof ApiFailure ? error : null
      const rejected = failure?.code === 'validation' ? failure.fields : []
      setErrors(rejected)
      setProblem(failure?.code === 'system_role' ? 'systemRole' : rejected.length > 0 ? 'saveRejected' : notSaved(error))
    } finally {
      setSending(false)
    }
  }

  const save = () =>
    role
      ? send(() => api.updateRole(role.id, { name, permissions: granted }))
      : send(
          () => api.createRole(name, granted),
          (saved) => (window.location.hash = rolePath(saved.id)),
        )

  const title = role ? named('role', role.name) : t('newRole')
  const back = (
    <a className="button" href={ROLES_PATH}>
      <ArrowLeft aria-hidden="true" size={17} />
      {t('backToList')}
    </a>
  )

  if (role?.isSystem) {
    return (
      <>
        <ScreenHeader icon={<ShieldCheck aria-hidden="true" size={22} />} title={title}>
          {back}
        </ScreenHeader>
        <Notice tone="info">{t('systemRole')}</Notice>
      </>
    )
  }

  return (
    <>
      <ScreenHeader icon={<ShieldCheck aria-hidden="true" size={22} />} title={title}>
        {back}
      </ScreenHeader>
      <form
        className="form"
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          if (sending) return
          if (!holdBack(event.currentTarget, ['name'], { name }, { setErrors, setProblem })) void save()
        }}
      >
        <FormProblem problem={standingProblem(problem, errors, { name })}>
          {errors
            .filter((error) => error.field === 'permissions')
            .map((error) => (
              <p key={error.code}>{describeError(error)}</p>
            ))}
        </FormProblem>
        {said && (
          <Notice tone="success" role="status">
            {t(said)}
          </Notice>
        )}

        <TextField
          name="name"
          required
          label={t('roleName')}
          value={name}
          onChange={setName}
          errors={errors.filter((error) => error.field === 'name')}
          maxLength={100}
          autoComplete="off"
        />

        {/* Drawn from the catalog of the server: a new document shows up here without touching the interface. */}
        {catalog.packages.map((module) => (
          <section key={module.name} className="panel" aria-label={module.label}>
            <h2>{module.label}</h2>
            {module.documents.map((document) => {
              const see: See = scopeOf(document.read) ?? 'none'
              const actions = [
                { key: document.create, label: t('createPermission'), hint: t('createNeedsSee') },
                { key: document.update, label: t('updatePermission'), hint: t('updateNeedsSee') },
                { key: document.history, label: t('historyPermission'), hint: t('historyNeedsSee') },
                // Only where the document takes a conversation: elsewhere there is nothing to grant.
                ...(document.comment ? [{ key: document.comment, label: t('commentPermission'), hint: t('commentNeedsSee') }] : []),
              ]
              return (
                <div key={document.key} className="panel-body">
                  <fieldset>
                    <legend>
                      {document.label}: {t('see')}
                    </legend>
                    {(['none', 'own', 'all'] as const).filter((option) => option !== 'own' || document.readOwn !== false).map((option) => (
                      <label key={option} className="choice">
                        <input
                          type="radio"
                          name={`see-${document.key}`}
                          checked={see === option}
                          onChange={() => setSee(document.read, actions.map((action) => action.key), option)}
                        />
                        {t(`see.${option}`)}
                      </label>
                    ))}
                  </fieldset>
                  {actions.map((action) => (
                    <label key={action.key} className="choice">
                      <input
                        type="checkbox"
                        checked={scopeOf(action.key) !== undefined}
                        onChange={(event) => setAction(document.read, action.key, event.target.checked, document.readOwn !== false)}
                      />
                      <span>
                        {document.label}: {action.label}
                        {/* The hint speaks of the own ones: where there are none it is not said. */}
                        {document.readOwn !== false && <span className="hint">{action.hint}</span>}
                      </span>
                    </label>
                  ))}
                </div>
              )
            })}
          </section>
        ))}

        <section className="panel" aria-label={t('coreGroup')}>
          <h2>{t('coreGroup')}</h2>
          <div className="panel-body">
            {catalog.core.map((view) => (
              <label key={view} className="choice">
                <input type="checkbox" checked={scopeOf(view) !== undefined} onChange={(event) => setView(view, event.target.checked)} />
                <span>
                  {named('view', view)}
                  {view === USERS_VIEW && <span className="hint">{t('usersViewWarning')}</span>}
                  {view === CHANGE_LOG_VIEW && <span className="hint">{t('changeLogViewWarning')}</span>}
                  {view === EXPORT && <span className="hint">{t('exportNeedsView')}</span>}
                </span>
              </label>
            ))}
          </div>
        </section>

        <div className="form-actions">
          <button type="submit" className="primary" aria-disabled={sending || undefined}>
            {t(sending ? 'saving' : 'save')}
          </button>
          <a className="button plain" href={ROLES_PATH}>
            {t('cancel')}
          </a>
        </div>
      </form>

      {role && (
        <section className="panel" aria-label={t('state')}>
          {role.isActive ? (
            <div className="action-row">
              <div>
                <strong>{t('deactivateRole')}</strong>
                <p className="hint">{t('deactivateRoleEffect')}</p>
              </div>
              {asking ? (
                <div className="form-actions">
                  <button type="button" className="danger" aria-disabled={sending || undefined} onClick={() => void send(() => api.updateRole(role.id, { is_active: false }))}>
                    {t('confirm')}
                  </button>
                  <button type="button" className="plain" onClick={() => setAsking(false)}>
                    {t('cancel')}
                  </button>
                </div>
              ) : (
                <button type="button" className="danger" onClick={() => setAsking(true)}>
                  {t('deactivateRole')}
                </button>
              )}
            </div>
          ) : (
            <div className="action-row">
              <div>
                <strong>{t('reactivateRole')}</strong>
                <p className="hint">{t('reactivateRoleEffect')}</p>
              </div>
              <button type="button" aria-disabled={sending || undefined} onClick={() => void send(() => api.updateRole(role.id, { is_active: true }))}>
                {t('reactivateRole')}
              </button>
            </div>
          )}
        </section>
      )}
    </>
  )
}
