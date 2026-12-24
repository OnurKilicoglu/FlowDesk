import {
  Building2, FolderKanban, History, LayoutDashboard, ListChecks, LogOut, Menu, Moon, Settings, Sun, UserRound, UsersRound, X, type LucideIcon,
} from 'lucide-react'
import { useEffect, useState } from 'react'
import { NavLink, Outlet, useLocation, useMatch } from 'react-router'
import { toast } from '@/components/ui/toast'
import { logout } from '@/features/auth/api'
import { useSession } from '@/features/auth/session'
import { NotificationBell } from '@/features/notifications/NotificationCenter'
import { pickWorkspace, useWorkspaces } from '@/features/workspaces/api'
import { WorkspaceSwitcher } from '@/features/workspaces/WorkspaceSwitcher'
import { followWorkspace, startRealtime, useRealtimeState } from '@/lib/realtime'
import { useTheme } from '@/lib/theme'
import { t, type TextKey } from '@/lib/i18n'
import { LanguageButton } from './LanguageButton'
import { Logo } from './Logo'

const item =
  'flex min-h-11 w-full cursor-pointer items-center gap-3 rounded-lg px-3 text-sm font-medium text-[#c3cfe6] hover:bg-white/8 hover:text-white'

function NavItem({ to, icon: Icon, label }: { to: string; icon: LucideIcon; label: TextKey }) {
  return (
    <NavLink to={to} className={({ isActive }) => `${item} ${isActive ? 'bg-white/12 text-white' : ''}`}>
      <Icon aria-hidden className="size-5" />
      {t(label)}
    </NavLink>
  )
}

export function AppShell() {
  const { user } = useSession()
  const { isDark, toggle } = useTheme()
  const [leaving, setLeaving] = useState(false)
  const [menuOpen, setMenuOpen] = useState(false)
  const { pathname } = useLocation()
  const slug = useMatch('/w/:slug/*')?.params.slug
  const { data: workspaces = [] } = useWorkspaces()
  // Outside a workspace (on the account page, say) the navigation keeps pointing at the last one.
  const current = slug ? workspaces.find((w) => w.slug === slug) : pickWorkspace(workspaces)

  const realtime = useRealtimeState()
  const currentId = current?.id ?? null

  useEffect(() => setMenuOpen(false), [pathname])
  useEffect(startRealtime, [])
  useEffect(() => followWorkspace(currentId), [currentId])

  const signOut = () => {
    setLeaving(true)
    logout().catch(() => {
      setLeaving(false)
      toast(t('Could not sign out. Try again.'), 'error')
    })
  }

  return (
    <div className="flex min-h-dvh flex-col md:flex-row">
      <a href="#content" className="sr-only z-10 bg-surface p-3 focus:not-sr-only focus:absolute">
        {t('Skip to content')}
      </a>
      <header className="on-navy bg-sidebar p-3 md:sticky md:top-0 md:flex md:h-dvh md:w-60 md:overflow-y-auto md:shrink-0 md:flex-col md:p-4">
        <div className="flex items-center justify-between px-1 md:px-3 md:pt-2 md:pb-6">
          <Logo />
          <div className="flex items-center gap-1">
            <NotificationBell />
          <button
            type="button"
            aria-expanded={menuOpen}
            aria-controls="menu"
            aria-label={t('Menu')}
            onClick={() => setMenuOpen(!menuOpen)}
            className="cursor-pointer rounded-lg p-3 text-white hover:bg-white/8 md:hidden"
          >
            {menuOpen ? <X aria-hidden className="size-5" /> : <Menu aria-hidden className="size-5" />}
          </button>
          </div>
        </div>
        <div id="menu" className={`${menuOpen ? 'flex' : 'hidden'} flex-col gap-1 pt-3 md:flex md:flex-1 md:pt-0`}>
          {workspaces.length > 0 && <WorkspaceSwitcher current={current} workspaces={workspaces} />}
          <nav aria-label={t('Main')} className="mt-3 flex flex-col gap-1 md:flex-1">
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
            {current?.role === 'Owner' && (
              <NavItem to={`/w/${current.slug}/settings`} icon={Settings} label="Settings" />
            )}
            <NavItem to="/account" icon={UserRound} label="Account" />
          </nav>
          <p role="status" className="px-3 text-sm text-[#f5c97a]">
            {realtime === 'offline' && t('Live updates are paused, reconnecting…')}
          </p>
          <LanguageButton className={item} />
          <button type="button" onClick={toggle} className={item}>
            {isDark ? <Sun aria-hidden className="size-5" /> : <Moon aria-hidden className="size-5" />}
            {isDark ? t('Light mode') : t('Dark mode')}
          </button>
          <button type="button" onClick={signOut} disabled={leaving} className={item}>
            <LogOut aria-hidden className="size-5" />
            {t('Sign out')}
          </button>
          <div className="mt-2 border-t border-white/12 px-3 pt-3 text-sm">
            <p className="truncate font-medium text-white">{user?.fullName}</p>
            <p className="truncate text-[#9fb0d0]">{user?.email}</p>
          </div>
        </div>
      </header>
      <main id="content" tabIndex={-1} className="min-w-0 flex-1 px-4 py-8 outline-none md:px-10">
        <Outlet />
      </main>
    </div>
  )
}
