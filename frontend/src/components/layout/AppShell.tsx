import {
  Building2, FolderKanban, History, LayoutDashboard, ListChecks, Settings, UserRound, UsersRound, type LucideIcon,
} from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { NavLink, Outlet, useLocation, useMatch } from 'react-router'
import { pickWorkspace, useWorkspaces } from '@/features/workspaces/api'
import { WorkspaceSwitcher } from '@/features/workspaces/WorkspaceSwitcher'
import { t, type TextKey } from '@/lib/i18n'
import { followWorkspace, startRealtime, useRealtimeState } from '@/lib/realtime'
import { Logo } from './Logo'
import { TopBar } from './TopBar'

function NavItem({ to, icon: Icon, label }: { to: string; icon: LucideIcon; label: TextKey }) {
  return (
    <NavLink
      to={to}
      className={({ isActive }) =>
        `flex min-h-11 items-center gap-3 rounded-lg px-3 text-sm font-medium hover:bg-white/8 hover:text-white ${
          isActive ? 'bg-white/12 text-white' : 'text-[#c3cfe6]'
        }`
      }
    >
      <Icon aria-hidden className="size-5" />
      {t(label)}
    </NavLink>
  )
}

export function AppShell() {
  const [menuOpen, setMenuOpen] = useState(false)
  const sidebar = useRef<HTMLElement>(null)
  const menuButton = useRef<HTMLButtonElement>(null)
  const { pathname } = useLocation()
  const slug = useMatch('/w/:slug/*')?.params.slug
  const { data: workspaces = [] } = useWorkspaces()
  // Outside a workspace (on the account page, say) the navigation keeps pointing at the last one.
  const current = slug ? workspaces.find((w) => w.slug === slug) : pickWorkspace(workspaces)
  const currentId = current?.id ?? null
  const isOffline = useRealtimeState() === 'offline'

  useEffect(startRealtime, [])
  useEffect(() => followWorkspace(currentId), [currentId])
  useEffect(() => setMenuOpen(false), [pathname])

  // On small screens the navigation covers the page, so the focus moves in and Escape leads out.
  useEffect(() => {
    if (!menuOpen) return
    sidebar.current?.querySelector<HTMLElement>('a, button')?.focus()
    const onKey = (event: KeyboardEvent) => {
      if (event.key !== 'Escape' || event.defaultPrevented) return
      setMenuOpen(false)
      menuButton.current?.focus()
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [menuOpen])

  return (
    <div className="min-h-dvh md:flex">
      <a href="#content" className="sr-only z-50 bg-surface p-3 focus:not-sr-only focus:absolute">
        {t('Skip to content')}
      </a>
      <aside
        ref={sidebar}
        id="navigation"
        className={`on-navy z-30 flex-col gap-3 bg-sidebar p-4 max-md:fixed max-md:inset-x-0 max-md:top-14 max-md:bottom-0 md:sticky md:top-0 md:flex md:h-dvh md:w-60 md:shrink-0 ${
          menuOpen ? 'flex' : 'hidden'
        }`}
      >
        <div className="hidden px-3 pt-1 pb-3 md:block">
          <Logo />
        </div>
        {workspaces.length > 0 && <WorkspaceSwitcher current={current} workspaces={workspaces} />}
        <nav aria-label={t('Main')} className="-mx-1 flex min-h-0 flex-col gap-1 overflow-y-auto p-1">
          {current && (
            <>
              <NavItem to={`/w/${current.slug}/dashboard`} icon={LayoutDashboard} label="Dashboard" />
              <NavItem to={`/w/${current.slug}/customers`} icon={Building2} label="Customers" />
              <NavItem to={`/w/${current.slug}/projects`} icon={FolderKanban} label="Projects" />
              <NavItem to={`/w/${current.slug}/my-tasks`} icon={ListChecks} label="My tasks" />
              <NavItem to={`/w/${current.slug}/members`} icon={UsersRound} label="Members" />
              <NavItem to={`/w/${current.slug}/activity`} icon={History} label="Activity history" />
            </>
          )}
          {current?.role === 'Owner' && <NavItem to={`/w/${current.slug}/settings`} icon={Settings} label="Settings" />}
          <NavItem to="/account" icon={UserRound} label="Account" />
        </nav>
      </aside>
      <div className="min-w-0 flex-1">
        <TopBar menuOpen={menuOpen} onToggleMenu={() => setMenuOpen(!menuOpen)} menuButton={menuButton} />
        <p
          role="status"
          className={isOffline ? 'border-b border-line bg-canvas px-4 py-2 text-center text-sm font-medium' : ''}
        >
          {isOffline && t('Live updates are paused, reconnecting…')}
        </p>
        <main id="content" tabIndex={-1} className="px-4 py-8 outline-none md:px-10">
          <Outlet />
        </main>
      </div>
    </div>
  )
}
