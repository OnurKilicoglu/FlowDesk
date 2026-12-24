import { LogOut, Moon, Sun, UserRound } from 'lucide-react'
import { useState } from 'react'
import { NavLink, Outlet } from 'react-router'
import { toast } from '@/components/ui/toast'
import { logout } from '@/features/auth/api'
import { useSession } from '@/features/auth/session'
import { useTheme } from '@/lib/theme'
import { Logo } from './Logo'

const item =
  'flex min-h-11 cursor-pointer items-center gap-3 rounded-lg px-3 text-sm font-medium text-[#c3cfe6] hover:bg-white/8 hover:text-white'

export function AppShell() {
  const { user } = useSession()
  const { isDark, toggle } = useTheme()
  const [leaving, setLeaving] = useState(false)

  const signOut = () => {
    setLeaving(true)
    logout().catch(() => {
      setLeaving(false)
      toast('Could not sign out. Try again.', 'error')
    })
  }

  return (
    <div className="flex min-h-dvh flex-col md:flex-row">
      <a href="#content" className="sr-only z-10 bg-surface p-3 focus:not-sr-only focus:absolute">
        Skip to content
      </a>
      <header className="on-navy flex items-center gap-1 bg-sidebar px-4 py-2 md:sticky md:top-0 md:h-dvh md:w-60 md:shrink-0 md:flex-col md:items-stretch md:p-4">
        <div className="mr-auto md:mr-0 md:px-3 md:pt-2 md:pb-6">
          <Logo />
        </div>
        <nav aria-label="Main" className="md:flex-1">
          <NavLink to="/account" className={({ isActive }) => `${item} ${isActive ? 'bg-white/12 text-white' : ''}`}>
            <UserRound aria-hidden className="size-5" />
            <span className="sr-only md:not-sr-only">Account</span>
          </NavLink>
        </nav>
        <button type="button" onClick={toggle} className={item}>
          {isDark ? <Sun aria-hidden className="size-5" /> : <Moon aria-hidden className="size-5" />}
          <span className="sr-only md:not-sr-only">{isDark ? 'Light mode' : 'Dark mode'}</span>
        </button>
        <button type="button" onClick={signOut} disabled={leaving} className={item}>
          <LogOut aria-hidden className="size-5" />
          <span className="sr-only md:not-sr-only">Sign out</span>
        </button>
        <div className="hidden border-t border-white/12 px-3 pt-4 text-sm md:mt-3 md:block">
          <p className="truncate font-medium text-white">{user?.fullName}</p>
          <p className="truncate text-[#9fb0d0]">{user?.email}</p>
        </div>
      </header>
      <main id="content" tabIndex={-1} className="min-w-0 flex-1 px-4 py-8 outline-none md:px-10">
        <Outlet />
      </main>
    </div>
  )
}
