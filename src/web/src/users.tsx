// SPDX-License-Identifier: LGPL-3.0-or-later
import { ArrowLeft, CircleCheck, CircleOff, Ellipsis, KeyRound, Lock, Pencil, UserPlus, Users } from 'lucide-react'
import { type CSSProperties, type ReactNode, useEffect, useRef, useState } from 'react'
import { api, ApiFailure, type FieldError, type NamedRole, notSaved, type UserAccount, type UserChange } from './api'
import { FormProblem, PasswordField, TextField } from './forms'
import { describeError, type MessageKey, named, nameOf, type Said, t } from './messages'
import { NEW_USER_PATH, userPasswordPath, userPath, USERS_PATH } from './paths'
import { holdBack, onlyMissing, standingProblem } from './required'
import { Loaded } from './screens'
import { useAccount } from './session'
import { ScreenHeader } from './shell'
import { Notice, ScreenMessage, Tag } from './ui'
import { rebased, useLoad, useLoaded } from './useLoad'
import { useReviewGuard } from './useReviewGuard'

type AccountState = 'inactive' | 'locked' | 'temporary' | 'active'

const stateOf = (user: UserAccount): AccountState =>
  !user.isActive ? 'inactive' : user.isLocked ? 'locked' : user.mustChangePassword ? 'temporary' : 'active'

// Each state with the colour of what it means and its own icon: the colour never says it alone.
const TAG = {
  locked: { tone: 'danger', Icon: Lock },
  temporary: { tone: 'warning', Icon: KeyRound },
  active: { tone: 'success', Icon: CircleCheck },
  inactive: { tone: 'neutral', Icon: CircleOff },
} as const

function StateTag({ user }: { user: UserAccount }) {
  const state = stateOf(user)
  const { tone, Icon } = TAG[state]
  return (
    <Tag tone={tone} icon={<Icon aria-hidden="true" size={14} />}>
      {t(`state.${state}`)}
    </Tag>
  )
}

const roleNames = (roles: NamedRole[]) => roles.map((role) => named('role', role.name)).join(', ')

const REFUSALS: Partial<Record<string, MessageKey>> = { own_account: 'ownAccount' }

/** What to say of a change the server did not make. */
function refusalOf(error: unknown): { problem: Said; fields: FieldError[] } {
  const failure = error instanceof ApiFailure ? error : null
  const fields = failure?.code === 'validation' ? failure.fields : []
  const sentence = failure && REFUSALS[failure.code]
  return { problem: sentence ?? (fields.length > 0 ? 'saveRejected' : notSaved(error)), fields }
}

/** What `.menu` measures in styles.css: its place is worked out before it is drawn. */
const MENU_WIDTH = 220

/**
 * A button that opens a short list of actions. The list is placed against the window, not the
 * table, so a table that scrolls does not cut it.
 */
function MoreMenu({ label, children }: { label: string; children: (close: () => void) => ReactNode }) {
  const [place, setPlace] = useState<CSSProperties | null>(null)
  const wrapper = useRef<HTMLSpanElement>(null)
  const button = useRef<HTMLButtonElement>(null)
  const close = () => setPlace(null)

  useEffect(() => {
    if (!place) return
    const away = (event: Event) => {
      if (!(event.target instanceof Node) || !wrapper.current?.contains(event.target)) close()
    }
    const key = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return
      close()
      button.current?.focus()
    }
    document.addEventListener('pointerdown', away)
    // The cursor went on to something else of the page: the menu does not stay over it.
    document.addEventListener('focusin', away)
    document.addEventListener('keydown', key)
    window.addEventListener('scroll', close, true)
    window.addEventListener('resize', close)
    return () => {
      document.removeEventListener('pointerdown', away)
      document.removeEventListener('focusin', away)
      document.removeEventListener('keydown', key)
      window.removeEventListener('scroll', close, true)
      window.removeEventListener('resize', close)
    }
  }, [place])

  function toggle() {
    if (place) return close()
    const rect = button.current!.getBoundingClientRect()
    // Against the button by its right side, and never past either side of the window: on a phone the button is at the left.
    const right = Math.max(8, Math.min(window.innerWidth - rect.right, window.innerWidth - MENU_WIDTH - 8))
    // Near the bottom of the window the list opens upwards.
    setPlace(window.innerHeight - rect.bottom < 200 ? { right, bottom: window.innerHeight - rect.top + 4 } : { right, top: rect.bottom + 4 })
  }

  return (
    <span className="more" ref={wrapper}>
      <button ref={button} type="button" aria-haspopup="true" aria-expanded={place !== null} aria-label={label} onClick={toggle}>
        <Ellipsis aria-hidden="true" size={17} />
        <span className="visually-hidden">{t('more')}</span>
      </button>
      {place && (
        // What is chosen goes away with the list: the cursor is left on the button that opens it.
        <div className="menu" style={place} onClick={() => button.current?.focus()}>
          {children(close)}
        </div>
      )}
    </span>
  )
}

/** The accounts. Creating and editing lead to other screens; the list only does what needs no form. */
export function UsersScreen() {
  const load = useLoad('users', api.users)

  return (
    <>
      <ScreenHeader icon={<Users aria-hidden="true" size={22} />} title={t('users')}>
        <a className="button primary" href={NEW_USER_PATH}>
          <UserPlus aria-hidden="true" size={17} />
          {t('newUser')}
        </a>
      </ScreenHeader>
      <Loaded load={load}>{(users) => <UsersTable initial={users} />}</Loaded>
    </>
  )
}

function UsersTable({ initial }: { initial: UserAccount[] }) {
  const me = useAccount()
  const [users, setUsers] = useLoaded(initial)
  /** The account whose deactivation is being confirmed, in its own row. */
  const [confirming, setConfirming] = useState<string | null>(null)
  const [problem, setProblem] = useState<Said>('')
  const [said, setSaid] = useState<Said>('')
  const [sending, setSending] = useState(false)

  async function change(user: UserAccount, what: UserChange) {
    if (sending) return
    setSending(true)
    setProblem('')
    setSaid('')
    try {
      const next = await api.updateUser(user.id, what)
      setUsers((current) => current.map((candidate) => (candidate.id === next.id ? next : candidate)))
      setConfirming(null)
      setSaid('done')
    } catch (error) {
      setProblem(refusalOf(error).problem)
    } finally {
      setSending(false)
    }
  }

  return (
    <>
      <FormProblem problem={problem} />
      {said && (
        <Notice tone="success" role="status">
          {t(said)}
        </Notice>
      )}
      <div className="panel table-scroll">
        <table>
          <thead>
            <tr>
              <th scope="col">{t('username')}</th>
              <th scope="col">{t('fullName')}</th>
              <th scope="col">{t('userRoles')}</th>
              <th scope="col">{t('state')}</th>
              <th scope="col">{t('actions')}</th>
            </tr>
          </thead>
          <tbody>
            {users.map((user) => (
              <tr key={user.id}>
                <td>
                  <a href={userPath(user.id)}>{user.username}</a>
                </td>
                <td data-label={t('fullName')}>{nameOf(user)}</td>
                <td data-label={t('userRoles')}>{user.roles.length > 0 ? roleNames(user.roles) : <span className="muted">{t('withoutRoles')}</span>}</td>
                <td data-label={t('state')}>
                  <StateTag user={user} />
                </td>
                <td className="actions" data-label={t('actions')}>
                  {user.id === me.account.id ? (
                    <span className="muted">{t('yourAccount')}</span>
                  ) : user.isSystem ? (
                    // Seen and not touched: no action is offered (change 0-2-2, decision 8).
                    <span className="muted">{t('systemAccount')}</span>
                  ) : confirming === user.id ? (
                    <div className="row-actions" role="group" aria-label={t('confirmDeactivate', { name: nameOf(user) })}>
                      <span>{t('confirmDeactivateShort')}</span>
                      <button type="button" className="danger" aria-disabled={sending || undefined} onClick={() => void change(user, { is_active: false })}>
                        {t('confirm')}
                      </button>
                      <button type="button" className="plain" onClick={() => setConfirming(null)}>
                        {t('cancel')}
                      </button>
                    </div>
                  ) : (
                    <div className="row-actions">
                      <a className="button" href={userPath(user.id)} aria-label={t('editOf', { name: nameOf(user) })}>
                        <Pencil aria-hidden="true" size={15} />
                        {t('edit')}
                      </a>
                      <MoreMenu label={t('moreOf', { name: nameOf(user) })}>
                        {(close) => (
                          <>
                            {/* It needs a password typed: that is a form, and forms live in the screen of the account. */}
                            <a className="button" href={userPasswordPath(user.id)}>
                              {t('setTemporary')}
                            </a>
                            {user.isLocked && (
                              <button
                                type="button"
                                onClick={() => {
                                  close()
                                  void change(user, { unlock: true })
                                }}
                              >
                                {t('unlock')}
                              </button>
                            )}
                            {user.isActive ? (
                              <button
                                type="button"
                                onClick={() => {
                                  close()
                                  setConfirming(user.id)
                                }}
                              >
                                {t('deactivate')}
                              </button>
                            ) : (
                              <button
                                type="button"
                                onClick={() => {
                                  close()
                                  void change(user, { is_active: true })
                                }}
                              >
                                {t('reactivate')}
                              </button>
                            )}
                          </>
                        )}
                      </MoreMenu>
                    </div>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}

function RoleChoices({ roles, chosen, onChange }: { roles: NamedRole[]; chosen: string[]; onChange: (ids: string[]) => void }) {
  return (
    <fieldset>
      <legend>{t('userRoles')}</legend>
      <p className="hint">{t('rolesSum')}</p>
      {roles.map((role) => (
        <label key={role.id} className="choice">
          <input
            type="checkbox"
            name="roles"
            checked={chosen.includes(role.id)}
            onChange={(event) => onChange(event.target.checked ? [...chosen, role.id] : chosen.filter((id) => id !== role.id))}
          />
          {named('role', role.name)}
        </label>
      ))}
    </fieldset>
  )
}

const STEPS: MessageKey[] = ['step.data', 'step.roles', 'step.password', 'step.review']

// What each step asks to be filled before going on (decision 0033). The roles step asks for nothing:
// the server accepts an account without roles.
const STEP_REQUIRED: Record<number, string[]> = { 1: ['given_name', 'first_surname', 'username'], 3: ['password'] }

// Where each rejected field was asked, to take the person back to it.
const STEP_OF: Record<string, number> = { given_name: 1, first_surname: 1, second_surname: 1, username: 1, roles: 2, password: 3 }

/** A new account, asked in four steps. Nothing is created until the review is confirmed. */
export function NewUserScreen() {
  const roles = useLoad('assignable-roles', api.assignableRoles)
  return (
    <>
      <ScreenHeader icon={<UserPlus aria-hidden="true" size={22} />} title={t('newUser')} />
      <Loaded load={roles}>{(assignable) => <NewUserSteps roles={assignable} />}</Loaded>
    </>
  )
}

function NewUserSteps({ roles }: { roles: NamedRole[] }) {
  const [step, setStep] = useState(1)
  const [values, setValues] = useState({ given_name: '', first_surname: '', second_surname: '', username: '', password: '' })
  const [chosen, setChosen] = useState<string[]>([])
  const [errors, setErrors] = useState<FieldError[]>([])
  const [problem, setProblem] = useState<Said>('')
  const [sending, setSending] = useState(false)
  const [created, setCreated] = useState<UserAccount>()
  const review = useReviewGuard<HTMLHeadingElement>(step === 4)

  const set = (field: keyof typeof values) => (value: string) => setValues((current) => ({ ...current, [field]: value }))
  const of = (field: string) => errors.filter((error) => error.field === field)

  /** Leaving a step forgets what it was asked to fill; what the server rejected stays. */
  function settle() {
    if (errors.length === 0 || !onlyMissing(errors)) return
    setErrors([])
    setProblem('')
  }

  async function create() {
    if (sending) return
    setSending(true)
    setErrors([])
    setProblem('')
    try {
      setCreated(await api.createUser({ ...values, roles: chosen }))
    } catch (error) {
      const rejected = error instanceof ApiFailure && error.code === 'validation' ? error.fields : []
      setErrors(rejected)
      setProblem(rejected.length > 0 ? 'saveRejected' : notSaved(error))
      // Back to the step of the first thing the server pointed at.
      const steps = rejected.filter((e) => Object.hasOwn(STEP_OF, e.field)).map((e) => STEP_OF[e.field]!)
      if (steps.length > 0) setStep(Math.min(...steps))
    } finally {
      setSending(false)
    }
  }

  function restart() {
    setCreated(undefined)
    setValues({ given_name: '', first_surname: '', second_surname: '', username: '', password: '' })
    setChosen([])
    setStep(1)
  }

  if (created) {
    return (
      <div className="panel">
        <div className="panel-body">
          <h2>{t('accountCreated')}</h2>
          <p role="status">{t('accountCreatedLead', { name: nameOf(created), username: created.username })}</p>
          <div className="form-actions">
            <a className="button primary" href={USERS_PATH}>
              {t('backToList')}
            </a>
            <button type="button" onClick={restart}>
              {t('createAnother')}
            </button>
          </div>
        </div>
      </div>
    )
  }

  const chosenNames = roles.filter((role) => chosen.includes(role.id))

  return (
    <form
      className="form boxed"
      noValidate
      onSubmit={(event) => {
        event.preventDefault()
        if (sending) return
        if (holdBack(event.currentTarget, STEP_REQUIRED[step] ?? [], values, { setErrors, setProblem })) return
        if (step === 4) return review.isTooSoon() ? undefined : void create()
        settle()
        setStep(step + 1)
      }}
    >
      <ol className="steps" aria-label={t('steps')}>
        {STEPS.map((key, index) => (
          <li key={key} className={index + 1 < step ? 'done' : undefined} aria-current={index + 1 === step ? 'step' : undefined}>
            <span className="number">{index + 1}</span>
            {t(key)}
          </li>
        ))}
      </ol>
      <p className="lead">{t('stepOf', { n: step, total: STEPS.length })}</p>
      {step === 4 && (
        <h2 ref={review.named} tabIndex={-1}>
          {t('setupTitle.review')}
        </h2>
      )}
      <FormProblem problem={standingProblem(problem, errors, values)}>
        {of('roles').map((error) => (
          <p key={error.code}>{describeError(error)}</p>
        ))}
      </FormProblem>

      {step === 1 && (
        <>
          <TextField
            name="given_name"
            required
            label={t('personName')}
            value={values.given_name}
            onChange={set('given_name')}
            errors={of('given_name')}
            autoComplete="off"
          />
          <TextField
            name="first_surname"
            required
            label={t('firstSurname')}
            value={values.first_surname}
            onChange={set('first_surname')}
            errors={of('first_surname')}
            autoComplete="off"
          />
          <TextField
            name="second_surname"
            label={t('secondSurname')}
            value={values.second_surname}
            onChange={set('second_surname')}
            errors={of('second_surname')}
            autoComplete="off"
            optional
          />
          <TextField
            name="username"
            required
            label={t('username')}
            value={values.username}
            onChange={set('username')}
            errors={of('username')}
            hint={t('usernameRule')}
            autoComplete="off"
          />
        </>
      )}

      {step === 2 && (
        <>
          <RoleChoices roles={roles} chosen={chosen} onChange={setChosen} />
          <p className="hint">{t('mayHaveNoRoles')}</p>
        </>
      )}

      {step === 3 && (
        <>
          {/* Typed once and in sight: it has to be dictated to the person. */}
          <PasswordField
            name="password"
            required
            label={t('temporaryPasswordLabel')}
            value={values.password}
            onChange={set('password')}
            errors={of('password')}
            visible
            autoComplete="off"
          />
          <p className="hint">{t('temporaryNote')}</p>
        </>
      )}

      {step === 4 && (
        <dl className="record panel">
          <div>
            <dt>{t('fullName')}</dt>
            <dd>{[values.given_name, values.first_surname, values.second_surname].map((part) => part.trim()).filter(Boolean).join(' ')}</dd>
          </div>
          <div>
            <dt>{t('username')}</dt>
            <dd>{values.username}</dd>
          </div>
          <div>
            <dt>{t('userRoles')}</dt>
            <dd>{chosenNames.length > 0 ? roleNames(chosenNames) : t('withoutRoles')}</dd>
          </div>
        </dl>
      )}

      <div className="form-actions">
        {step > 1 && (
          <button
            type="button"
            onClick={() => {
              settle()
              setStep(step - 1)
            }}
          >
            {t('previous')}
          </button>
        )}
        <button type="submit" className="primary" aria-disabled={sending || undefined}>
          {step < 4 ? t('next') : t(sending ? 'creatingAccount' : 'createAccount')}
        </button>
        <a className="button plain" href={USERS_PATH}>
          {t('cancel')}
        </a>
      </div>
    </form>
  )
}

/** One account: its roles and what can be done to its access. Never the own account. */
export function UserScreen({ id, action }: { id: string; action?: string }) {
  const load = useLoad(`user/${id}`, () => Promise.all([api.users(), api.assignableRoles()]))
  return (
    <Loaded load={load}>
      {([users, roles]) => {
        const user = users.find((candidate) => candidate.id === id)
        return user ? <UserDetail key={user.id} initial={user} roles={roles} action={action} /> : <ScreenMessage tone="warning" role="alert"><p>{t('notFound')}</p></ScreenMessage>
      }}
    </Loaded>
  )
}

const idsOf = (roles: NamedRole[]) => roles.map((role) => role.id)

function UserDetail({ initial, roles, action }: { initial: UserAccount; roles: NamedRole[]; action?: string }) {
  const me = useAccount()
  const [chosen, setChosen] = useState(() => idsOf(initial.roles))
  // A role somebody else took away meanwhile is not left marked, to be given back; what the person marked stays.
  const [user, setUser] = useLoaded(initial, (next, before) => setChosen(rebased(chosen, idsOf(before.roles), idsOf(next.roles), (id) => id)))
  const [asking, setAsking] = useState<'deactivate' | 'password' | null>(action === 'password' ? 'password' : null)
  const [temporary, setTemporary] = useState('')
  const [errors, setErrors] = useState<FieldError[]>([])
  const [problem, setProblem] = useState<Said>('')
  const [said, setSaid] = useState<Said>('')
  const [sending, setSending] = useState(false)

  const isOwn = user.id === me.account.id

  /** Cancelling the temporary password forgets what was typed and what was said of it. */
  function cancelPassword() {
    const rest = errors.filter((error) => error.field !== 'password')
    setAsking(null)
    setTemporary('')
    setErrors(rest)
    if (rest.length === 0 && errors.length > 0) setProblem('')
  }

  async function change(what: UserChange) {
    if (sending) return
    setSending(true)
    setErrors([])
    setProblem('')
    setSaid('')
    try {
      const next = await api.updateUser(user.id, what)
      setUser(next)
      setChosen(idsOf(next.roles))
      setAsking(null)
      setTemporary('')
      setSaid('done')
    } catch (error) {
      const refusal = refusalOf(error)
      setErrors(refusal.fields)
      setProblem(refusal.problem)
    } finally {
      setSending(false)
    }
  }

  return (
    <>
      <ScreenHeader icon={<Users aria-hidden="true" size={22} />} title={nameOf(user)}>
        <a className="button" href={USERS_PATH}>
          <ArrowLeft aria-hidden="true" size={17} />
          {t('backToList')}
        </a>
      </ScreenHeader>

      <dl className="record panel">
        <div>
          <dt>{t('username')}</dt>
          <dd>{user.username}</dd>
        </div>
        <div>
          <dt>{t('fullName')}</dt>
          <dd>{nameOf(user)}</dd>
        </div>
        <div>
          <dt>{t('state')}</dt>
          <dd>
            <StateTag user={user} />
          </dd>
        </div>
      </dl>

      <FormProblem problem={standingProblem(problem, errors, { password: temporary })}>
        {errors
          .filter((error) => error.field === 'roles')
          .map((error) => (
            <p key={error.code}>{describeError(error)}</p>
          ))}
      </FormProblem>
      {said && (
        <Notice tone="success" role="status">
          {t(said)}
        </Notice>
      )}

      {isOwn ? (
        <Notice tone="info">{t('ownAccount')}</Notice>
      ) : user.isSystem ? null : (
        <>
          <form
            className="form boxed"
            onSubmit={(event) => {
              event.preventDefault()
              void change({ roles: chosen })
            }}
          >
            <RoleChoices roles={roles} chosen={chosen} onChange={setChosen} />
            <div className="form-actions">
              <button type="submit" className="primary" aria-disabled={sending || undefined}>
                {t('saveRoles')}
              </button>
            </div>
          </form>

          <section className="panel" aria-labelledby="access-title">
            <h2 id="access-title">{t('access')}</h2>

            {user.isLocked && (
              <div className="action-row">
                <div>
                  <strong>{t('unlock')}</strong>
                  <p className="hint">{t('unlockEffect')}</p>
                </div>
                <button type="button" aria-disabled={sending || undefined} onClick={() => void change({ unlock: true })}>
                  {t('unlock')}
                </button>
              </div>
            )}

            <div className="action-row">
              <div>
                <strong>{t('setTemporary')}</strong>
                <p className="hint">{t('setTemporaryEffect')}</p>
              </div>
              {asking === 'password' ? (
                <form
                  className="form"
                  style={{ flex: '1 1 100%' }}
                  onSubmit={(event) => {
                    event.preventDefault()
                    if (sending) return
                    if (!holdBack(event.currentTarget, ['password'], { password: temporary }, { setErrors, setProblem })) void change({ password: temporary })
                  }}
                >
                  <PasswordField
                    name="password"
                    required
                    label={t('temporaryPasswordLabel')}
                    value={temporary}
                    onChange={setTemporary}
                    errors={errors.filter((error) => error.field === 'password')}
                    visible
                    autoComplete="off"
                  />
                  <div className="form-actions">
                    <button type="submit" className="primary" aria-disabled={sending || undefined}>
                      {t('setTemporary')}
                    </button>
                    <button type="button" className="plain" onClick={cancelPassword}>
                      {t('cancel')}
                    </button>
                  </div>
                </form>
              ) : (
                <button type="button" onClick={() => setAsking('password')}>
                  {t('setTemporary')}
                </button>
              )}
            </div>

            {user.isActive ? (
              <div className="action-row">
                <div>
                  <strong>{t('deactivate')}</strong>
                  <p className="hint">{t('deactivateEffect')}</p>
                </div>
                {asking === 'deactivate' ? (
                  <div className="form-actions" role="group" aria-label={t('confirmDeactivate', { name: nameOf(user) })}>
                    <span>{t('confirmDeactivate', { name: nameOf(user) })}</span>
                    <button type="button" className="danger" aria-disabled={sending || undefined} onClick={() => void change({ is_active: false })}>
                      {t('confirm')}
                    </button>
                    <button type="button" className="plain" onClick={() => setAsking(null)}>
                      {t('cancel')}
                    </button>
                  </div>
                ) : (
                  <button type="button" className="danger" onClick={() => setAsking('deactivate')}>
                    {t('deactivate')}
                  </button>
                )}
              </div>
            ) : (
              <div className="action-row">
                <div>
                  <strong>{t('reactivate')}</strong>
                  <p className="hint">{t('reactivateEffect')}</p>
                </div>
                <button type="button" aria-disabled={sending || undefined} onClick={() => void change({ is_active: true })}>
                  {t('reactivate')}
                </button>
              </div>
            )}
          </section>
        </>
      )}
    </>
  )
}
