import { Outlet } from 'react-router'
import { Logo } from './Logo'
import { LanguageMenu, ThemeToggle } from './Preferences'

export function AuthLayout() {
  return (
    <div className="relative grid min-h-dvh grid-rows-[auto_1fr] lg:grid-cols-[5fr_7fr] lg:grid-rows-1">
      <header className="relative overflow-hidden bg-sidebar p-6 lg:p-10">
        <Logo />
        <svg
          viewBox="0 0 300 300"
          aria-hidden
          className="absolute -right-10 -bottom-16 hidden w-4/5 lg:block"
        >
          <g fill="#1b2d52">
            <rect width="86" height="300" rx="14" />
            <rect x="100" width="86" height="300" rx="14" />
            <rect x="200" width="86" height="300" rx="14" />
          </g>
          <g fill="#2c4374">
            <rect x="10" y="12" width="66" height="54" rx="8" />
            <rect x="10" y="76" width="66" height="38" rx="8" />
            <rect x="10" y="124" width="66" height="54" rx="8" />
            <rect x="110" y="12" width="66" height="38" rx="8" />
            <rect x="210" y="12" width="66" height="54" rx="8" />
          </g>
          <rect x="110" y="60" width="66" height="54" rx="8" fill="#2dd4bf" />
        </svg>
      </header>
      {/* Over the navy header on small screens, over the page on large ones. */}
      <div className="absolute top-4 right-4 z-10 flex gap-1 text-[#c3cfe6] lg:text-ink-muted">
        <ThemeToggle />
        <LanguageMenu />
      </div>
      <main className="mx-auto w-full max-w-md self-start px-6 py-12 lg:self-center">
        <Outlet />
      </main>
    </div>
  )
}
