// SPDX-License-Identifier: LGPL-3.0-or-later
import { ChevronDown, KeyRound, LogOut, PanelLeft, Search, X } from 'lucide-react'
import { type MouseEvent, type ReactNode, type Ref, useEffect, useRef, useState } from 'react'
import type { SignedIn } from './api'
import osmeLogoDark from './brand/osme-logo-dark.svg'
import { type Language, nameOf, t, useLanguage } from './messages'
import type { NavGroup } from './navigation'
import { PASSWORD_PATH } from './paths'
import { Initials } from './ui'

const STORAGE_KEY = 'osme.sidebar'

function useIsMobile(onExitMobile?: () => void): boolean {
  const [mobile, setMobile] = useState(() => (typeof window !== 'undefined' ? window.innerWidth < 768 : false))
  const exitRef = useRef(onExitMobile)
  useEffect(() => {
    exitRef.current = onExitMobile
  })
  useEffect(() => {
    const onResize = () => {
      const next = window.innerWidth < 768
      setMobile(next)
      if (!next) exitRef.current?.()
    }
    window.addEventListener('resize', onResize)
    return () => window.removeEventListener('resize', onResize)
  }, [])
  return mobile
}

interface Remembered {
  folded: string[]
  hidden: boolean
}

/** What this browser remembers of the sidebar. Storage may be unavailable: then nothing is remembered. */
function remembered(): Remembered {
  try {
    const stored = JSON.parse(window.localStorage.getItem(STORAGE_KEY) ?? '{}') as Partial<Remembered>
    return { folded: Array.isArray(stored.folded) ? stored.folded : [], hidden: stored.hidden === true }
  } catch {
    return { folded: [], hidden: false }
  }
}

function remember(state: Remembered) {
  try {
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(state))
  } catch {
    // Without storage the sidebar simply starts open every time.
  }
}

/** Lowercase and without accents, so "usu" finds "Usuarios" and "ajus" finds "Ajustes". */
const plain = (text: string) => text.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase()

interface FrameProps {
  account: SignedIn
  groups: NavGroup[]
  /** The first part of the current route. */
  section: string
  /** What goes after the option in the breadcrumbs, such as "Nuevo". */
  detail?: string
  /** Inside a record of the option: the option is then a way back, not the page in sight. */
  nested?: boolean
  onSignOut: () => void
  children: ReactNode
}

/** The account of whoever is inside: its name opens what can be done with it. */
function AccountMenu({ account, onSignOut }: { account: SignedIn; onSignOut: () => void }) {
  const [open, setOpen] = useState(false)
  const { language, changeLanguage } = useLanguage()
  const wrapper = useRef<HTMLDivElement>(null)
  const button = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    if (!open) return
    const away = (event: Event) => {
      if (!(event.target instanceof Node) || !wrapper.current?.contains(event.target)) setOpen(false)
    }
    const key = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return
      setOpen(false)
      button.current?.focus()
    }
    document.addEventListener('pointerdown', away)
    // The cursor went on to something else of the page: the menu does not stay over it.
    document.addEventListener('focusin', away)
    document.addEventListener('keydown', key)
    return () => {
      document.removeEventListener('pointerdown', away)
      document.removeEventListener('focusin', away)
      document.removeEventListener('keydown', key)
    }
  }, [open])

  return (
    <div className="account" ref={wrapper}>
      <button ref={button} type="button" className="account-button" aria-haspopup="menu" aria-expanded={open} onClick={() => setOpen(!open)}>
        <Initials name={nameOf(account.account)} />
        <span className="account-name">{nameOf(account.account)}</span>
        <ChevronDown aria-hidden="true" size={15} />
      </button>
      {open && (
        <div className="account-menu">
          <p className="account-who">
            <strong>{nameOf(account.account)}</strong>
            <span>{account.account.username}</span>
          </p>
          <div className="menu-lang" role="group" aria-label={t('languageLabel')}>
            {(['es', 'en'] as const).map((code: Language) => (
              <button
                key={code}
                type="button"
                aria-pressed={language === code}
                className={language === code ? 'active' : undefined}
                onClick={() => {
                  changeLanguage(code)
                  setOpen(false)
                  // The one that was pressed goes away with the menu.
                  button.current?.focus()
                }}
              >
                {t(code === 'es' ? 'languageSpanish' : 'languageEnglish')}
              </button>
            ))}
          </div>
          <div role="menu" aria-label={t('accountMenu')}>
            <a role="menuitem" href={PASSWORD_PATH} onClick={() => setOpen(false)}>
              <KeyRound aria-hidden="true" size={17} />
              {t('changePassword')}
            </a>
            <button
              type="button"
              role="menuitem"
              onClick={() => {
                setOpen(false)
                onSignOut()
              }}
            >
              <LogOut aria-hidden="true" size={17} />
              {t('signOut')}
            </button>
          </div>
        </div>
      )}
    </div>
  )
}

/** The frame of every screen with a session: top bar, sidebar, breadcrumbs and the screen itself. */
export function Frame({ account, groups, section, detail, nested, onSignOut, children }: FrameProps) {
  const [state, setState] = useState(remembered)
  const [query, setQuery] = useState('')
  const [drawerOpen, setDrawerOpen] = useState(false)
  const menuButton = useRef<HTMLButtonElement>(null)
  const drawerSearch = useRef<HTMLInputElement>(null)
  const isMobile = useIsMobile(() => setDrawerOpen(false))

  // Loaded again with the drawer open, the page is left on its entry of the history with no drawer to close.
  useEffect(() => {
    if (!(window.history.state as { drawer?: boolean } | null)?.drawer) return
    window.history.replaceState(null, '')
    window.history.back()
  }, [])

  useEffect(() => {
    if (!drawerOpen) return
    const opener = menuButton.current
    const close = () => setDrawerOpen(false)
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') close()
    }
    drawerSearch.current?.focus()
    // An entry of its own in the history: going back closes the drawer and not the screen under it.
    window.history.pushState({ drawer: true }, '')
    window.addEventListener('popstate', close)
    document.addEventListener('keydown', onKey)
    return () => {
      window.removeEventListener('popstate', close)
      document.removeEventListener('keydown', onKey)
      setQuery('')
      opener?.focus()
      // Closed by any other means, that entry has nothing left to close.
      if ((window.history.state as { drawer?: boolean } | null)?.drawer) window.history.back()
    }
  }, [drawerOpen])

  /** An option chosen in the drawer takes the place of its entry in the history. */
  function chooseFromDrawer(event: MouseEvent<HTMLElement>) {
    const link = (event.target as HTMLElement).closest('a')
    if (!drawerOpen || !link || event.ctrlKey || event.metaKey || event.shiftKey) return
    event.preventDefault()
    if (link.href !== window.location.href) window.location.replace(link.href)
    setDrawerOpen(false)
  }

  const update = (next: Remembered) => {
    setState(next)
    remember(next)
  }

  const currentGroup = groups.find((group) => group.items.some((item) => item.section === section))
  const currentItem = currentGroup?.items.find((item) => item.section === section)
  const module = currentGroup?.module

  const wanted = plain(query.trim())
  const shown = groups
    .map((group) => ({ ...group, items: wanted ? group.items.filter((item) => plain(item.label).includes(wanted)) : group.items }))
    .filter((group) => group.items.length > 0)

  // The group of the screen in sight is always open; while searching, every match is in sight.
  const isOpen = (group: NavGroup) => wanted !== '' || group.key === currentGroup?.key || !state.folded.includes(group.key)

  const toggle = (group: NavGroup) =>
    update({
      ...state,
      folded: state.folded.includes(group.key) ? state.folded.filter((key) => key !== group.key) : [...state.folded, group.key],
    })

  // The search lives in the top bar: what it finds has to be seen, also with the sidebar hidden.
  const sidebarShown = !state.hidden || wanted !== ''

  return (
    <div className="frame">
      {/* With the drawer open, it is all there is: the rest is out of reach until it closes. */}
      <header className="app-header" inert={drawerOpen}>
        {module?.hasLogo ? (
          <img className="logo" src={`/api/packages/${encodeURIComponent(module.name)}/logo-dark`} alt={module.label} />
        ) : (
          <img className="logo" src={osmeLogoDark} alt={t('appName')} />
        )}
        {module && <p className="where">{module.label}</p>}
        <button
          ref={menuButton}
          type="button"
          className="icon"
          aria-label={t((isMobile ? drawerOpen : sidebarShown) ? 'hideSidebar' : 'showSidebar')}
          aria-expanded={isMobile ? drawerOpen : sidebarShown}
          aria-controls="sidebar"
          onClick={() => {
            if (isMobile) return setDrawerOpen(true)
            // While searching the sidebar is in sight whatever is remembered, and the button says "hide":
            // it does so, by emptying the search and leaving the sidebar hidden.
            if (wanted !== '') {
              setQuery('')
              update({ ...state, hidden: true })
            } else {
              update({ ...state, hidden: !state.hidden })
            }
          }}
        >
          <PanelLeft aria-hidden="true" size={18} />
        </button>
        <div className="search">
          <Search aria-hidden="true" size={16} />
          <label className="visually-hidden" htmlFor="option-search">
            {t('searchOptions')}
          </label>
          <input id="option-search" type="search" placeholder={t('searchOptions')} value={query} onChange={(event) => setQuery(event.target.value)} />
        </div>
        <p className="company">{account.company?.name}</p>
        <AccountMenu account={account} onSignOut={onSignOut} />
      </header>

      <div className={drawerOpen ? 'frame-body drawer-open' : 'frame-body'}>
        {drawerOpen && <div className="drawer-backdrop" onClick={() => setDrawerOpen(false)} aria-hidden="true" />}
        {/* Hidden, it slides out of sight and stays in the page: out of reach of the keyboard and of a screen reader. */}
        <nav
          id="sidebar"
          className={drawerOpen ? 'sidebar drawer-open' : 'sidebar'}
          aria-label={t('mainNavigation')}
          aria-hidden={(isMobile ? drawerOpen : sidebarShown) ? undefined : true}
          inert={!(isMobile ? drawerOpen : sidebarShown)}
          onClick={chooseFromDrawer}
        >
          {drawerOpen && (
            <div className="drawer-head">
              <div className="drawer-search">
                <Search aria-hidden="true" size={16} />
                <label className="visually-hidden" htmlFor="drawer-option-search">
                  {t('searchOptions')}
                </label>
                <input
                  ref={drawerSearch}
                  id="drawer-option-search"
                  type="search"
                  placeholder={t('searchOptions')}
                  value={query}
                  onChange={(event) => setQuery(event.target.value)}
                />
              </div>
              <button
                type="button"
                className="icon drawer-close"
                aria-label={t('closeMenu')}
                onClick={() => setDrawerOpen(false)}
              >
                <X aria-hidden="true" size={18} />
              </button>
            </div>
          )}
          {shown.length === 0 && (
            <p className="nothing" role="status">
              {t('noOptionsFound')}
            </p>
          )}
          {shown.map((group) => {
            const open = isOpen(group)
            return (
              <div key={group.key}>
                <button
                  type="button"
                  className="group-title plain"
                  aria-expanded={open}
                  aria-controls={`nav-${group.key}`}
                  onClick={() => toggle(group)}
                >
                  {group.label}
                  <ChevronDown aria-hidden="true" size={14} />
                </button>
                {open && (
                  <div id={`nav-${group.key}`}>
                    {/* The catalogs of a module go after its documents, under a title of their own. */}
                    {[false, true].map((ofCatalogs) => {
                      const items = group.items.filter((item) => (item.isCatalog === true) === ofCatalogs)
                      if (items.length === 0) return null
                      return (
                        <div key={String(ofCatalogs)}>
                          {ofCatalogs && (
                            <p className="subgroup-title" id={`nav-${group.key}-catalogs`}>
                              {t('catalogs')}
                            </p>
                          )}
                          <ul aria-labelledby={ofCatalogs ? `nav-${group.key}-catalogs` : undefined}>
                            {items.map((item) => (
                              <li key={item.href}>
                                <a href={item.href} aria-current={item.section === section ? 'page' : undefined}>
                                  {item.icon}
                                  {item.label}
                                </a>
                              </li>
                            ))}
                          </ul>
                        </div>
                      )
                    })}
                  </div>
                )}
              </div>
            )
          })}
        </nav>

        <div className="frame-main" inert={drawerOpen}>
          <main>
            {currentItem && (
              <nav className="crumbs" aria-label={t('breadcrumbs')}>
                {currentGroup && (
                  <>
                    <span>{currentGroup.label}</span>
                    <span aria-hidden="true">›</span>
                  </>
                )}
                {detail || nested ? <a href={currentItem.href}>{currentItem.label}</a> : <span aria-current="page">{currentItem.label}</span>}
                {detail && (
                  <>
                    <span aria-hidden="true">›</span>
                    <span aria-current="page">{detail}</span>
                  </>
                )}
              </nav>
            )}
            {children}
          </main>
        </div>
      </div>
    </div>
  )
}

interface ScreenHeaderProps {
  /** What the screen is about, drawn: the icon of the document or of the screen of the core. */
  icon?: ReactNode
  title: string
  /** One line that says what the screen is for. */
  lead?: string
  /** The actions of the screen; the main one goes last. */
  children?: ReactNode
  /** The title, for a screen that gives it the cursor back after one of its actions. */
  titleRef?: Ref<HTMLHeadingElement>
}

/** How every screen starts: what it is, what it is for and the one thing to do. */
export function ScreenHeader({ icon, title, lead, children, titleRef }: ScreenHeaderProps) {
  return (
    <div className="screen-header">
      {icon && (
        <span className="screen-icon" aria-hidden="true">
          {icon}
        </span>
      )}
      <div className="titles">
        <h1 ref={titleRef} tabIndex={titleRef ? -1 : undefined}>
          {title}
        </h1>
        {lead && <p className="lead">{lead}</p>}
      </div>
      {children && <div className="screen-actions">{children}</div>}
    </div>
  )
}
