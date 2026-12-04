// SPDX-License-Identifier: LGPL-3.0-or-later
import { ScrollText, ShieldCheck, SlidersHorizontal, Users } from 'lucide-react'
import type { ReactNode } from 'react'
import type { DocumentSummary, PackageSummary, SignedIn } from './api'
import { t } from './messages'
import { CHANGE_LOG_PATH, listPath, ROLES_PATH, SETTINGS_PATH, USERS_PATH } from './paths'
import { can, VIEW } from './session'
import { DocumentIcon } from './ui'

export interface NavItem {
  href: string
  label: string
  icon: ReactNode
  /** The first part of the route this option owns. */
  section: string
  /** A catalog of the module: it goes after its documents, under the title of the catalogs. */
  isCatalog?: boolean
}

export interface NavGroup {
  key: string
  label: string
  /** The package behind the group, when it is one: the header shows its logo. */
  module?: PackageSummary
  items: NavItem[]
}

export const CORE_GROUP = 'core'

/**
 * What the account can enter, grouped by the module that brings it. Nothing here is a list of
 * modules written in the interface: the groups are whatever the server delivers.
 */
export function navigationOf(account: SignedIn, documents: DocumentSummary[], packages: PackageSummary[]): NavGroup[] {
  const groups: NavGroup[] = []
  for (const module of [...packages].sort((a, b) => a.label.localeCompare(b.label))) {
    const items = documents
      .filter((document) => document.package === module.name)
      // The documents of work first, then the catalogs; each kind in the order the server gave.
      .sort((a, b) => Number(a.isCatalog === true) - Number(b.isCatalog === true))
      .map((document) => ({
        href: listPath(document.key),
        // Where a document is many it goes by its plural, when the module declares one.
        label: document.pluralLabel ?? document.label,
        icon: <DocumentIcon name={document.icon} />,
        section: document.key,
        isCatalog: document.isCatalog === true,
      }))
    if (items.length > 0) groups.push({ key: module.name, label: module.label, module, items })
  }

  const core: NavItem[] = []
  if (can(account, VIEW.users)) core.push({ href: USERS_PATH, label: t('users'), icon: <Users aria-hidden="true" size={18} />, section: 'users' })
  if (can(account, VIEW.roles)) core.push({ href: ROLES_PATH, label: t('roles'), icon: <ShieldCheck aria-hidden="true" size={18} />, section: 'roles' })
  if (can(account, VIEW.settings)) core.push({ href: SETTINGS_PATH, label: t('accessSettings'), icon: <SlidersHorizontal aria-hidden="true" size={18} />, section: 'access-settings' })
  if (can(account, VIEW.changeLog)) core.push({ href: CHANGE_LOG_PATH, label: t('changeLog'), icon: <ScrollText aria-hidden="true" size={18} />, section: 'change-log' })
  if (core.length > 0) groups.push({ key: CORE_GROUP, label: t('coreGroup'), items: core })
  return groups
}
