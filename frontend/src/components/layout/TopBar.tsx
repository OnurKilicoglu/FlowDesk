import { LogOut, Menu as MenuIcon, UserRound, X } from 'lucide-react'
import { useState, type Ref } from 'react'
import { useNavigate } from 'react-router'
import { iconButton, Menu } from '@/components/ui/Menu'
import { toast } from '@/components/ui/toast'
import { logout } from '@/features/auth/api'
import { useSession } from '@/features/auth/session'
import { NotificationBell } from '@/features/notifications/NotificationCenter'
import { t } from '@/lib/i18n'
import { LanguageMenu, ThemeToggle } from './Preferences'

type Props = { menuOpen: boolean; onToggleMenu: () => void; menuButton: Ref<HTMLButtonElement> }

export function TopBar({ menuOpen, onToggleMenu, menuButton }: Props) {
  return (
    <header className="sticky top-0 z-20 flex h-14 items-center gap-1 border-b border-line bg-surface px-2 text-ink-muted sm:px-4 md:px-6">
      <button
        ref={menuButton}
        type="button"
        aria-expanded={menuOpen}
        aria-controls="navigation"
        aria-label={t('Menu')}
        onClick={onToggleMenu}
        className={`${iconButton} md:hidden`}
      >
        {menuOpen ? <X aria-hidden className="size-5" /> : <MenuIcon aria-hidden className="size-5" />}
      </button>
      <img src="/favicon.svg" alt="FlowDesk" className="size-8 md:hidden" />
      <div className="ml-auto flex items-center gap-0.5 sm:gap-1">
        <NotificationBell />
        <ThemeToggle />
        <LanguageMenu />
        <ProfileMenu />
      </div>
    </header>
  )
}

const initials = (name: string) => {
  const words = name.trim().split(/\s+/)
  return ((words[0]?.[0] ?? '') + (words.length > 1 ? (words.at(-1)?.[0] ?? '') : '')).toLocaleUpperCase('tr')
}

function ProfileMenu() {
  const { user } = useSession()
  const navigate = useNavigate()
  const [leaving, setLeaving] = useState(false)
  if (!user) return null

  const signOut = () => {
    setLeaving(true)
    logout().catch(() => {
      setLeaving(false)
      toast(t('Could not sign out. Try again.'), 'error')
    })
  }

  return (
    <Menu
      label={t('Profile menu, {name}', { name: user.fullName })}
      trigger={
        <span
          aria-hidden
          className="grid size-8 place-items-center rounded-full bg-accent text-xs font-semibold text-on-accent"
        >
          {initials(user.fullName)}
        </span>
      }
      header={
        <div className="mb-1 max-w-64 border-b border-line px-3 py-2">
          <p className="truncate font-medium">{user.fullName}</p>
          <p className="truncate text-ink-muted">{user.email}</p>
        </div>
      }
      items={[
        {
          key: 'account',
          label: t('Account'),
          icon: <UserRound aria-hidden className="size-4 text-ink-muted" />,
          onSelect: () => navigate('/account'),
        },
        {
          key: 'sign-out',
          label: t('Sign out'),
          icon: <LogOut aria-hidden className="size-4 text-ink-muted" />,
          disabled: leaving,
          onSelect: signOut,
        },
      ]}
    />
  )
}
