// SPDX-License-Identifier: LGPL-3.0-or-later
import { KeyRound } from 'lucide-react'
import { useEffect, useSyncExternalStore } from 'react'
import { api, type SessionState, type SignedIn } from './api'
import { PasswordForm, SetupScreen, SignInScreen, TemporaryPasswordScreen } from './access'
import { Splash } from './loading'
import { LanguageProvider, t, useLanguage } from './messages'
import { ChangeLogScreen } from './changelog'
import { PASSWORD_PATH } from './paths'
import { RecordScreen } from './record'
import { RoleScreen, RolesScreen } from './roles'
import { EditScreen, FormScreen, ListScreen } from './screens'
import { AccountContext, can, useSession, VIEW } from './session'
import { SettingsScreen } from './settings'
import { navigationOf } from './navigation'
import { Frame, ScreenHeader } from './shell'
import { ScreenMessage } from './ui'
import { useLoad } from './useLoad'
import { NewUserScreen, UserScreen, UsersScreen } from './users'

const subscribe = (notify: () => void) => {
  window.addEventListener('hashchange', notify)
  return () => window.removeEventListener('hashchange', notify)
}

/** `#/<section>`, `#/<section>/new`, `#/<section>/<id>` or `#/<section>/<id>/<action>`. A section is a document or a screen of the core. */
function useRoute() {
  const hash = useSyncExternalStore(subscribe, () => window.location.hash)
  const [section = '', rest = '', action = ''] = hash.replace(/^#\/?/, '').split('/').map(decoded)
  return { section, rest, action }
}

/** A part of the address as written. One that cannot be decoded stays as it came: it leads nowhere, and the screen says so. */
function decoded(part: string): string {
  try {
    return decodeURIComponent(part)
  } catch {
    return part
  }
}

function Unreachable({ retry }: { retry: () => void }) {
  return (
    <main>
      <ScreenMessage tone="danger" role="alert">
        <p>{t('loadFailed')}</p>
        <button type="button" onClick={retry}>
          {t('retry')}
        </button>
      </ScreenMessage>
    </main>
  )
}

/** A key held down is one press: what is refused is not sent again and again, which at the entrance would lock the account. */
function sendOnce(event: KeyboardEvent) {
  if (event.repeat && event.key === 'Enter' && event.target instanceof Element && event.target.matches('input, select, button[type="submit"]')) event.preventDefault()
}

/** The application decides its first screen from what the server says of whoever is in front of it. */
export default function App() {
  useEffect(() => {
    document.addEventListener('keydown', sendOnce)
    return () => document.removeEventListener('keydown', sendOnce)
  }, [])

  return (
    <LanguageProvider>
      <AppContent />
    </LanguageProvider>
  )
}

function AppContent() {
  const session = useSession()

  if (session.state.status === 'loading') return <Splash />
  if (session.state.status === 'error') return <Unreachable retry={session.reload} />

  const state = session.state.data
  // The address goes back to the start: whoever signs in next lands on their own first screen,
  // not on the one of who left, which they may not even be allowed to see.
  const leave = () =>
    api.signOut().then((signedOut) => {
      window.location.hash = ''
      session.set(signedOut)
    }, session.reload)

  if (state.state === 'signed_out') return <SignInScreen company={state.company?.name} onDone={session.set} />
  if (state.account.mustChangePassword) return <TemporaryPasswordScreen company={state.company?.name} onDone={session.set} onLeave={leave} />
  // Only the system account gets this far without a company: the initial setup is all it has (change 0-2-2).
  if (state.setupRequired) return <SetupScreen onDone={session.set} />

  return (
    <AccountContext.Provider value={state}>
      <Application account={state} onSignOut={leave} onChanged={session.set} />
    </AccountContext.Provider>
  )
}

function Application({ account, onSignOut, onChanged }: { account: SignedIn; onSignOut: () => void; onChanged: (state: SessionState) => void }) {
  const { section, rest, action } = useRoute()
  useLanguage()
  const load = useLoad(account.account.id, () => Promise.all([api.documents(), api.packages()]), account.account.id)
  const groups = load.state.status === 'ready' ? navigationOf(account, load.state.data[0], load.state.data[1]) : []
  const first = groups[0]?.items[0]?.href

  // With nothing chosen, the application opens the first thing the account can enter.
  useEffect(() => {
    if (!section && first) window.location.replace(first)
  }, [section, first])

  if (load.state.status === 'loading') return <Splash />
  if (load.state.status === 'error') return <Unreachable retry={load.retry} />

  const documents = load.state.data[0]
  const document = documents.find((candidate) => candidate.key === section)

  let screen
  // Whether the section in sight has records under it. Where it has none, what follows in the address is not a record.
  let hasRecords = false
  if (section === 'password') {
    screen = (
      <>
        <ScreenHeader icon={<KeyRound aria-hidden="true" size={22} />} title={t('passwordTitle')} />
        <PasswordForm
          cancelHref={first ?? PASSWORD_PATH}
          onDone={(next) => {
            onChanged(next)
            if (first) window.location.hash = first
          }}
        />
      </>
    )
  } else if (section === 'users' && can(account, VIEW.users)) {
    hasRecords = true
    screen = rest === '' ? <UsersScreen /> : rest === 'new' ? <NewUserScreen /> : <UserScreen key={`${rest}/${action}`} id={rest} action={action} />
  } else if (section === 'roles' && can(account, VIEW.roles)) {
    hasRecords = true
    screen = rest === '' ? <RolesScreen /> : <RoleScreen key={rest} id={rest === 'new' ? null : rest} />
  } else if (section === 'access-settings' && can(account, VIEW.settings)) {
    screen = <SettingsScreen />
  } else if (section === 'change-log' && can(account, VIEW.changeLog)) {
    screen = <ChangeLogScreen />
  } else if (document) {
    hasRecords = true
    const canCreate = can(account, `${document.key}.create`)
    screen =
      rest === '' ? (
        <ListScreen key={section} documentKey={section} canCreate={canCreate} />
      ) : rest === 'new' ? (
        <FormScreen key={section} documentKey={section} canCreate={canCreate} />
      ) : action === 'edit' ? (
        <EditScreen key={rest} documentKey={section} id={rest} />
      ) : (
        <RecordScreen key={rest} documentKey={section} id={rest} />
      )
  } else if (account.roles.length === 0) {
    // An account may exist without roles: it gets in and is told so.
    screen = <ScreenMessage tone="warning"><p>{t('noRoles')}</p></ScreenMessage>
  } else if (section) {
    screen = (
      <ScreenMessage tone="warning" role="alert">
        <p>{t('notFound')}</p>
      </ScreenMessage>
    )
  } else if (!first) {
    screen = <ScreenMessage tone="info"><p>{t('noDocuments')}</p></ScreenMessage>
  }

  const detail = hasRecords && rest === 'new' ? t('create') : undefined

  return (
    <Frame account={account} groups={groups} section={section} detail={detail} nested={hasRecords && rest !== ''} onSignOut={onSignOut}>
      {screen}
    </Frame>
  )
}
