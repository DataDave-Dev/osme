// SPDX-License-Identifier: LGPL-3.0-or-later
import { type ReactNode, useEffect, useRef, useState } from 'react'
import { api, type SessionState, type SignedIn, TIMED_OUT, UNREACHABLE } from './api'
import { FrontLogo } from './brand-logo'
import { FormProblem, PasswordField, PasswordRules, RepeatField, TextField } from './forms'
import { type Language, type MessageKey, t, useLanguage } from './messages'
import { splitPasswordErrors } from './password-rules'
import { holdBack, standingProblem } from './required'
import { useReviewGuard } from './useReviewGuard'
import { useSubmit } from './useSubmit'

function Padlock() {
  return (
    <svg aria-hidden="true" width="14" height="14" viewBox="0 0 14 14" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
      <rect x="2.5" y="6" width="9" height="6.5" rx="1" />
      <path d="M4.5 6V4.25a2.5 2.5 0 0 1 5 0V6" />
    </svg>
  )
}

function Eye() {
  return (
    <svg aria-hidden="true" width="20" height="20" viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
      <path d="M1.5 10S4.5 4 10 4s8.5 6 8.5 6-3 6-8.5 6-8.5-6-8.5-6Z" />
      <circle cx="10" cy="10" r="2.5" />
    </svg>
  )
}

function Check() {
  return (
    <svg aria-hidden="true" width="18" height="18" viewBox="0 0 18 18" fill="none" stroke="currentColor" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round">
      <path d="M4 9.5l3.5 3.5L14 5.5" />
    </svg>
  )
}

function Arrow({ back }: { back?: boolean }) {
  return (
    <svg aria-hidden="true" width="16" height="16" viewBox="0 0 16 16" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
      <path d={back ? 'M13 8H3M7 4L3 8l4 4' : 'M3 8h10M9 4l4 4-4 4'} />
    </svg>
  )
}

/** The hexagon of the logo, drawn in lines behind the brand half of the screens before a session (decision 0031). */
function Hexagons() {
  return (
    <svg aria-hidden="true" className="door-motif" viewBox="0 0 600 600" fill="none" strokeWidth="2" strokeLinejoin="round">
      <polygon points="300,40 525,170 525,430 300,560 75,430 75,170" opacity="0.6" />
      <path d="M300 300V560M300 300L525 170M300 300L75 170" opacity="0.6" />
      <polygon points="300,120 456,210 456,390 300,480 144,390 144,210" opacity="0.4" />
    </svg>
  )
}

interface DoorProps {
  /** The company being entered; before the initial setup there is none. */
  company?: string
  /** What the brand half says under the company: only the sign-in greets. */
  welcome?: string
  right?: ReactNode
  /** What the brand half carries instead of a company: the initial setup, which has none yet (decision 0030). */
  brand?: ReactNode
  children: ReactNode
}

/**
 * The screens before the application: no sidebar. One half carries the brand (the logo of the
 * module, the company and the licence) and the other the only thing there is to do.
 */
function Door({ company, welcome, right, brand, children }: DoorProps) {
  const { language, changeLanguage } = useLanguage()
  return (
    <div className={brand ? 'door setup' : 'door'}>
      <header className="door-brand">
        <Hexagons />
        <FrontLogo />
        {brand}
        {company && (
          <div className="door-company">
            <p className="door-label">{t('doorCompany')}</p>
            <p className="door-name">{company}</p>
            {welcome && <p className="door-welcome">{welcome}</p>}
          </div>
        )}
        <p className="door-licence">{t('doorLicence')}</p>
      </header>
      <div className="door-side">
        <div className="door-lang" role="group" aria-label={t('languageLabel')}>
          {(['es', 'en'] as const).map((code: Language) => (
            <button
              key={code}
              type="button"
              className={language === code ? 'lang-btn active' : 'lang-btn'}
              aria-pressed={language === code}
              onClick={() => changeLanguage(code)}
            >
              {t(code === 'es' ? 'languageSpanish' : 'languageEnglish')}
            </button>
          ))}
        </div>
        <main>{children}</main>
        <div className="door-note">
          {right ?? (
            <>
              <Padlock />
              {t('encrypted')}
            </>
          )}
        </div>
      </div>
    </div>
  )
}

const mismatch = (field: string) => [{ field, code: 'mismatch' }]

const USERNAME_KEY = 'osme.username'

// What the server gives back for a username: anything else kept there was not put by a sign-in.
// A copy of the rules of the server (UsernameRules.cs): if those change, this changes with them.
const USERNAME_SHAPE = /^[a-z0-9._-]{3,50}$/

/** The username this browser remembers for the sign-in. Storage may be unavailable: then none is. */
function rememberedUsername(): string {
  try {
    const kept = window.localStorage.getItem(USERNAME_KEY) ?? ''
    return USERNAME_SHAPE.test(kept) ? kept : ''
  } catch {
    return ''
  }
}

/** Only ever the username: the password is never kept by the interface. */
function rememberUsername(username: string | null) {
  try {
    if (username) window.localStorage.setItem(USERNAME_KEY, username)
    else window.localStorage.removeItem(USERNAME_KEY)
  } catch {
    // Without storage the username is simply typed every time.
  }
}

export function SignInScreen({ company, onDone }: { company?: string; onDone: (state: SignedIn) => void }) {
  const [remembered] = useState(rememberedUsername)
  const [username, setUsername] = useState(remembered)
  const [password, setPassword] = useState('')
  const [shown, setShown] = useState(false)
  // Ticked when a username was remembered; the first time, unticked.
  const [keep, setKeep] = useState(remembered !== '')
  const send = useSubmit(
    () => api.signIn(username, password),
    (state) => {
      // Kept or forgotten only once the sign-in worked: a refused one changes nothing.
      // What is kept is the username as the server knows it, not as it was typed.
      rememberUsername(keep ? state.account.username : null)
      onDone(state)
    },
    // Entering saves nothing: with no answer, all there is to say is that there was none.
    { invalid_credentials: 'invalidCredentials', too_many_attempts: 'tooManyAttempts', [TIMED_OUT]: 'loadFailed', [UNREACHABLE]: 'loadFailed' },
  )
  const { form } = send

  // With the username already there, what is left to type is the password.
  useEffect(() => {
    if (remembered) form.current?.querySelector<HTMLElement>('[name="password"]')?.focus()
  }, [form, remembered])

  // Both are asked for before sending, without asterisks: here it is plain what is needed (decision 0033).
  function submit(event: React.FormEvent) {
    event.preventDefault()
    if (send.sending) return
    if (!holdBack(send.form.current, ['username', 'password'], { username, password }, send)) void send.submit()
  }

  return (
    <Door company={company} welcome={t('signInWelcome')}>
      <div className="panel door-panel">
        <form ref={send.form} onSubmit={submit} noValidate className="form">
          <div className="door-title">
            <p className="eyebrow">{t('doorModule')}</p>
            <h1>{t('signInTitle')}</h1>
          </div>
          <FormProblem problem={standingProblem(send.problem, send.errors, { username, password })} />
          <TextField name="username" required="unmarked" label={t('username')} value={username} onChange={setUsername} errors={send.of('username')} autoComplete="username" />
          <TextField
            name="password"
            required="unmarked"
            label={t('password')}
            type={shown ? 'text' : 'password'}
            value={password}
            onChange={setPassword}
            errors={send.of('password')}
            autoComplete="current-password"
            control={
              <button type="button" className="plain" aria-label={t('showPassword')} aria-pressed={shown} onClick={() => setShown(!shown)}>
                <Eye />
              </button>
            }
          />
          <label className="choice">
            <input type="checkbox" name="remember" checked={keep} aria-disabled={send.sending || undefined} onChange={(event) => !send.sending && setKeep(event.target.checked)} />
            {t('rememberUsername')}
          </label>
          <div className="form-actions">
            <button type="submit" className="primary" aria-disabled={send.sending || undefined}>
              {t(send.sending ? 'signingIn' : 'signIn')}
            </button>
          </div>
          <p className="hint">{t('forgotPassword')}</p>
        </form>
      </div>
    </Door>
  )
}

const SETUP_STEPS = ['company', 'account', 'access', 'review'] as const
const REVIEW = SETUP_STEPS.length

// What each step asks to be filled before going on (decision 0033).
const SETUP_REQUIRED = [['company_name'], ['given_name', 'first_surname'], ['username', 'password', 'repeat']] as const

const SETUP_STEP_NAMES: Record<(typeof SETUP_STEPS)[number], MessageKey> = {
  company: 'setupStep.company',
  account: 'setupStep.account',
  access: 'setupStep.access',
  review: 'step.review',
}

// Where each rejected field was asked, to take the person back to it.
const SETUP_STEP_OF: Record<string, number> = {
  company_name: 1,
  given_name: 2,
  first_surname: 2,
  second_surname: 2,
  username: 3,
  password: 3,
  repeat: 3,
}

/**
 * The initial setup, asked in four steps (decision 0030). Nothing is created until the review is
 * confirmed. Going on asks only that what is required is not empty (decision 0033); everything
 * else the server decides at the end, and what it rejects takes the person back to the step where
 * it was asked. The system account fills it, already signed in (change 0-2-2).
 */
export function SetupScreen({ onDone }: { onDone: (state: SignedIn) => void }) {
  const [step, setStep] = useState(1)
  const [values, setValues] = useState({ company_name: '', given_name: '', first_surname: '', second_surname: '', username: '', password: '', repeat: '' })
  const set = (field: keyof typeof values) => (value: string) => setValues((current) => ({ ...current, [field]: value }))
  const send = useSubmit(() => {
    const { repeat: _repeat, ...form } = values
    return api.setup(form)
  }, onDone)
  const { errors, form } = send
  const review = useReviewGuard<HTMLHeadingElement>(step === REVIEW)

  // A rejection, from the server or from the interface, leads to the first step that has one;
  // its field takes the focus once that step is on screen. Any other change of step leaves the
  // cursor in the first field of the step that arrives (decision of 2026-11-30, design.md).
  const awaited = useRef(0)
  const shown = useRef(step)
  useEffect(() => {
    // Only the fields a step asked for: a name the map does not have, whatever it is, leads nowhere.
    const steps = errors.filter((error) => Object.hasOwn(SETUP_STEP_OF, error.field)).map((error) => SETUP_STEP_OF[error.field]!)
    if (steps.length === 0) return
    awaited.current = Math.min(...steps)
    setStep(awaited.current)
  }, [errors])
  useEffect(() => {
    const changed = shown.current !== step
    shown.current = step
    const rejected = awaited.current === step ? errors.find((error) => SETUP_STEP_OF[error.field] === step) : undefined
    if (awaited.current === step) awaited.current = 0
    const target = rejected ? `[name="${CSS.escape(rejected.field)}"]` : changed ? 'input' : null
    if (target) form.current?.querySelector<HTMLElement>(target)?.focus()
  }, [step, errors, form])

  function submit(event: React.FormEvent) {
    event.preventDefault()
    if (step < REVIEW) {
      // Going on asks only that what is required is not empty; the rest the server judges at the end.
      if (holdBack(form.current, SETUP_REQUIRED[step - 1]!, values, send)) return
      send.settle()
      setStep(step + 1)
    }
    else if (review.isTooSoon()) return
    // Besides what is empty, the only thing the interface checks: what was typed twice must match.
    else if (values.repeat !== values.password) send.refuse(mismatch('repeat'))
    else void send.submit()
  }

  const person = [values.given_name, values.first_surname, values.second_surname].map((part) => part.trim()).filter(Boolean).join(' ')
  // What a step already filled says under its name.
  const filled = [values.company_name.trim(), person, values.username.trim()]
  const current = SETUP_STEPS[step - 1]
  const password = splitPasswordErrors(send.of('password'), values.password)

  return (
    <Door
      brand={
        <div className="door-setup">
          <p className="door-label">{t('setupEyebrow')}</p>
          <p className="door-headline">{t('setupHeadline')}</p>
          <p className="door-once">{t('setupOnce')}</p>
          <ol className="door-steps" aria-label={t('steps')}>
            {SETUP_STEPS.map((key, index) => {
              const done = index + 1 < step
              return (
                <li key={key} className={done ? 'done' : undefined} aria-current={index + 1 === step ? 'step' : undefined}>
                  <span className="number">
                    {done ? <Check /> : index + 1}
                    {done && <span className="visually-hidden">{t('setupStep.done')}</span>}
                  </span>
                  <span className="name">{t(SETUP_STEP_NAMES[key])}</span>
                  {done && filled[index] && <span className="filled">{filled[index]}</span>}
                </li>
              )
            })}
          </ol>
        </div>
      }
    >
      <form ref={form} onSubmit={submit} noValidate className="setup-form">
        <div className="setup-progress">
          <p className="eyebrow">{t('stepOf', { n: step, total: REVIEW })}</p>
          <p className="visually-hidden">
            {step > 1
              ? t('setupStepsSummary', {
                  current: t(`setupStep.${current}` as MessageKey),
                  done: SETUP_STEPS.slice(0, step - 1).map((s) => t(`setupStep.${s}` as MessageKey)).join(', '),
                })
              : t('setupStepsSummaryNone', { current: t(`setupStep.${current}` as MessageKey) })}
          </p>
          <div className="setup-bar" aria-hidden="true">
            {SETUP_STEPS.map((key, index) => (
              <span key={key} className={index + 1 < step ? 'done' : index + 1 === step ? 'current' : undefined} />
            ))}
          </div>
        </div>
        <div key={current} className="setup-title">
          <h1 ref={review.named} tabIndex={-1}>
            {t(`setupTitle.${current}`)}
          </h1>
          <p className="lead">{t(`setupLead.${current}`)}</p>
        </div>
        <FormProblem problem={standingProblem(send.problem, errors, values)} />
        <div className="panel setup-panel">
          {step === 1 && (
            <div className="setup-fields">
              <TextField
                name="company_name"
                required
                label={t('companyName')}
                value={values.company_name}
                onChange={set('company_name')}
                errors={send.of('company_name')}
                autoComplete="organization"
              />
            </div>
          )}

          {step === 2 && (
            <div className="setup-fields">
              <TextField
                name="given_name"
                required
                label={t('personName')}
                value={values.given_name}
                onChange={set('given_name')}
                errors={send.of('given_name')}
                autoComplete="given-name"
              />
              <TextField
                name="first_surname"
                required
                label={t('firstSurname')}
                value={values.first_surname}
                onChange={set('first_surname')}
                errors={send.of('first_surname')}
                autoComplete="family-name"
              />
              <TextField
                name="second_surname"
                label={t('secondSurname')}
                value={values.second_surname}
                onChange={set('second_surname')}
                errors={send.of('second_surname')}
                autoComplete="off"
                optional
              />
            </div>
          )}

          {step === 3 && (
            <div className="setup-fields">
              <TextField
                name="username"
                required
                label={t('username')}
                value={values.username}
                onChange={set('username')}
                errors={send.of('username')}
                hint={t('usernameRule')}
                autoComplete="username"
              />
              {/* The rules run under both boxes, so the box and its list are laid one by one. */}
              <TextField
                name="password"
                required
                label={t('password')}
                type="password"
                value={values.password}
                onChange={set('password')}
                errors={password.others}
                problem={password.others.length === 0 && password.rules.length > 0 ? t('error.password_rules') : undefined}
                describedBy="f-password-rules"
                autoComplete="new-password"
              />
              <RepeatField
                password={values.password}
                name="repeat"
                required
                label={t('repeatPassword')}
                value={values.repeat}
                onChange={set('repeat')}
                errors={send.of('repeat')}
                autoComplete="new-password"
              />
              <PasswordRules id="f-password-rules" value={values.password} broken={password.rules} />
            </div>
          )}

          {step === REVIEW && (
            <dl className="record">
              <div>
                <dt>{t('companyName')}</dt>
                <dd>{filled[0]}</dd>
              </div>
              <div>
                <dt>{t('fullName')}</dt>
                <dd>{filled[1]}</dd>
              </div>
              <div>
                <dt>{t('username')}</dt>
                <dd>{filled[2]}</dd>
              </div>
            </dl>
          )}

          <div className="setup-actions">
            {step > 1 && (
              <button
                type="button"
                disabled={send.sending}
                onClick={() => {
                  send.settle()
                  setStep(step - 1)
                }}
              >
                <Arrow back />
                {t('previous')}
              </button>
            )}
            <button type="submit" className="primary" aria-disabled={send.sending || undefined}>
              {step < REVIEW ? t('next') : t(send.sending ? 'setupSubmitting' : 'setupSubmit')}
              <Arrow />
            </button>
          </div>
        </div>
      </form>
    </Door>
  )
}

/**
 * Changing the own password. With a temporary one it is the only screen there is, and the only
 * other thing to do is leave; otherwise it lives inside the application and can be cancelled.
 */
export function PasswordForm({ onDone, cancelHref }: { onDone: (state: SignedIn) => void; cancelHref?: string }) {
  const [values, setValues] = useState({ current_password: '', password: '', repeat: '' })
  const set = (field: keyof typeof values) => (value: string) => setValues((current) => ({ ...current, [field]: value }))
  const send = useSubmit(() => api.changePassword(values.current_password, values.password), onDone, { too_many_attempts: 'tooManyAttempts' })

  function submit(event: React.FormEvent) {
    event.preventDefault()
    if (send.sending) return
    if (holdBack(send.form.current, ['current_password', 'password', 'repeat'], values, send)) return
    if (values.repeat !== values.password) send.refuse(mismatch('repeat'))
    else void send.submit()
  }

  return (
    <form ref={send.form} onSubmit={submit} noValidate className={cancelHref ? 'form boxed' : 'form'}>
      <FormProblem problem={standingProblem(send.problem, send.errors, values)} />
      <TextField
        name="current_password"
        required
        label={t('currentPassword')}
        type="password"
        value={values.current_password}
        onChange={set('current_password')}
        errors={send.of('current_password')}
        autoComplete="current-password"
      />
      <PasswordField
        name="password"
        required
        label={t('newPassword')}
        value={values.password}
        onChange={set('password')}
        errors={send.of('password')}
        autoComplete="new-password"
      />
      <RepeatField
        password={values.password}
        name="repeat"
        required
        label={t('repeatNewPassword')}
        value={values.repeat}
        onChange={set('repeat')}
        errors={send.of('repeat')}
        autoComplete="new-password"
      />
      <div className="form-actions">
        <button type="submit" className="primary" aria-disabled={send.sending || undefined}>
          {t(send.sending ? 'changingPassword' : 'changePassword')}
        </button>
        {cancelHref && (
          <a className="button" href={cancelHref}>
            {t('cancel')}
          </a>
        )}
      </div>
    </form>
  )
}

export function TemporaryPasswordScreen({ company, onDone, onLeave }: { company?: string; onDone: (state: SessionState) => void; onLeave: () => void }) {
  return (
    <Door
      company={company}
      right={
        <button type="button" className="plain" onClick={onLeave}>
          {t('signOut')}
        </button>
      }
    >
      <div className="panel door-panel form">
        <div>
          <h1>{t('passwordTitle')}</h1>
          <p className="lead" role="status">
            {t('temporaryPassword')}
          </p>
        </div>
        <PasswordForm onDone={onDone} />
      </div>
    </Door>
  )
}
