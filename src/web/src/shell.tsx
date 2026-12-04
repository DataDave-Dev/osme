// SPDX-License-Identifier: LGPL-3.0-or-later
import { ChevronDown, KeyRound, LogOut, PanelLeft, Search } from 'lucide-react'
import { type ReactNode, type Ref, useEffect, useRef, useState } from 'react'
import type { SignedIn } from './api'
import osmeLogoDark from './brand/osme-logo-dark.svg'
import { nameOf, t } from './messages'
import type { NavGroup } from './navigation'
import { PASSWORD_PATH } from './paths'
import { Initials } from './ui'

const STORAGE_KEY = 'osme.sidebar'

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
    document.addEventListener('keydown', key)
    return () => {
      document.removeEventListener('pointerdown', away)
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
      <header className="app-header">
        <button
          type="button"
          className="icon"
          aria-label={t(sidebarShown ? 'hideSidebar' : 'showSidebar')}
          aria-expanded={sidebarShown}
          aria-controls="sidebar"
          onClick={() => {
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
        {module?.hasLogo ? (
          <img className="logo" src={`/api/packages/${encodeURIComponent(module.name)}/logo-dark`} alt={module.label} />
        ) : (
          <img className="logo" src={osmeLogoDark} alt={t('appName')} />
        )}
        {module && <p className="where">{module.label}</p>}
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

      <div className="frame-body">
        {/* Hidden, it slides out of sight and stays in the page: out of reach of the keyboard and of a screen reader. */}
        <nav id="sidebar" className="sidebar" aria-label={t('mainNavigation')} aria-hidden={sidebarShown ? undefined : true} inert={!sidebarShown}>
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

        <div className="frame-main">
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
