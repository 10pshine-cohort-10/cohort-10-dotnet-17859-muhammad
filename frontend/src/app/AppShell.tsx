import { useQuery } from '@tanstack/react-query'
import { clsx } from 'clsx'
import {
  Bell,
  KanbanSquare,
  LayoutDashboard,
  ListTodo,
  LogOut,
  Menu,
  ShieldCheck,
  UserRound,
  X,
  type LucideIcon,
} from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { NavLink, Outlet, useLocation, useNavigate } from 'react-router'
import { Alert } from '../components/ui/Alert'
import { Wordmark } from '../components/Wordmark'
import { useAuth } from '../features/auth/useAuth'
import { useRealtimeNotifications } from '../features/realtime/useRealtimeNotifications'
import { notificationsApi } from '../lib/api'

interface NavItemProps {
  to: string
  label: string
  icon: LucideIcon
  end?: boolean
  onNavigate?: () => void
  badge?: number
}

function NavItem({ to, label, icon: Icon, end, onNavigate, badge }: NavItemProps) {
  return (
    <NavLink
      to={to}
      end={end}
      onClick={onNavigate}
      className={({ isActive }) =>
        clsx(
          'flex items-center gap-3 border px-3 py-2 text-sm transition-colors duration-150',
          isActive
            ? 'border-line bg-surface font-medium text-ink'
            : 'border-transparent text-ink-soft hover:bg-surface/70 hover:text-ink',
        )
      }
    >
      {({ isActive }) => (
        <>
          <Icon aria-hidden="true" className="size-4" strokeWidth={1.8} />
          <span>{label}</span>
          <span className="ml-auto flex items-center gap-2">
            {badge && badge > 0 ? (
              <span className="min-w-5 bg-accent px-1.5 py-0.5 text-center text-[11px] leading-none font-medium text-surface tabular">
                {badge > 99 ? '99+' : badge}
                <span className="sr-only"> unread</span>
              </span>
            ) : null}
            <span
              aria-hidden="true"
              className={clsx('size-1.5', isActive ? 'bg-accent' : 'bg-transparent')}
            />
          </span>
        </>
      )}
    </NavLink>
  )
}

function SidebarContent({
  onNavigate,
  showWordmark = true,
}: {
  onNavigate?: () => void
  showWordmark?: boolean
}) {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const [signOutError, setSignOutError] = useState<string | null>(null)
  const isAdmin = user?.roles.includes('Admin') ?? false

  const notifications = useQuery({
    queryKey: ['notifications', 'summary'],
    queryFn: notificationsApi.summary,
    enabled: Boolean(user),
  })

  async function handleSignOut() {
    setSignOutError(null)
    try {
      await logout()
      navigate('/login', { replace: true })
    } catch {
      setSignOutError('Sign-out failed. The session is still active, try again.')
    }
  }

  return (
    <>
      {showWordmark ? <Wordmark /> : null}

      <nav aria-label="Primary" className={clsx('grid gap-1', showWordmark ? 'mt-10' : 'mt-2')}>
        <NavItem to="/" label="Today" icon={LayoutDashboard} end onNavigate={onNavigate} />
        <NavItem to="/tasks" label="Tasks" icon={ListTodo} onNavigate={onNavigate} />
        <NavItem to="/board" label="Board" icon={KanbanSquare} onNavigate={onNavigate} />
        <NavItem
          to="/notifications"
          label="Notifications"
          icon={Bell}
          badge={notifications.data?.unread}
          onNavigate={onNavigate}
        />
        <NavItem to="/profile" label="Profile" icon={UserRound} onNavigate={onNavigate} />
        {isAdmin ? (
          <NavItem to="/admin" label="Admin" icon={ShieldCheck} onNavigate={onNavigate} />
        ) : null}
      </nav>

      <div className="mt-auto border-t border-line pt-4">
        <p className="truncate text-sm font-medium text-ink">{user?.displayName}</p>
        <p className="truncate text-xs text-muted">{user?.email}</p>
        <button
          type="button"
          onClick={handleSignOut}
          className="mt-3 inline-flex items-center gap-2 text-sm text-ink-soft transition-colors hover:text-ink"
        >
          <LogOut aria-hidden="true" className="size-4" strokeWidth={1.8} />
          Sign out
        </button>
        {signOutError ? (
          <div className="mt-2">
            <Alert>Sign-out failed. The session is still active, try again.</Alert>
          </div>
        ) : null}
      </div>
    </>
  )
}

export function AppShell() {
  const [menuOpen, setMenuOpen] = useState(false)
  const panelRef = useRef<HTMLDivElement>(null)
  const location = useLocation()

  useRealtimeNotifications()

  useEffect(() => {
    const media = window.matchMedia?.('(min-width: 1024px)')
    if (!media) return

    function onBreakpointChange(event: MediaQueryListEvent) {
      if (event.matches) setMenuOpen(false)
    }

    media.addEventListener('change', onBreakpointChange)
    return () => media.removeEventListener('change', onBreakpointChange)
  }, [])

  useEffect(() => {
    if (!menuOpen) return

    function onKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        setMenuOpen(false)
        return
      }

      if (event.key !== 'Tab') return

      const panel = panelRef.current
      if (!panel) return

      const focusable = Array.from(
        panel.querySelectorAll<HTMLElement>(
          'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])',
        ),
      )

      if (focusable.length === 0) return

      const first = focusable[0]!
      const last = focusable[focusable.length - 1]!

      if (event.shiftKey && document.activeElement === first) {
        event.preventDefault()
        last.focus()
      } else if (!event.shiftKey && document.activeElement === last) {
        event.preventDefault()
        first.focus()
      }
    }

    document.addEventListener('keydown', onKeyDown)
    document.body.style.overflow = 'hidden'

    return () => {
      document.removeEventListener('keydown', onKeyDown)
      document.body.style.overflow = ''
    }
  }, [menuOpen])

  return (
    <div className="min-h-dvh lg:grid lg:grid-cols-[248px_minmax(0,1fr)]">
      <aside
        className="hidden border-r border-line px-5 py-6 lg:flex lg:flex-col"
        inert={menuOpen ? true : undefined}
      >
        <SidebarContent />
      </aside>

      <div className="flex min-h-dvh flex-col" inert={menuOpen ? true : undefined}>
        <header className="sticky top-0 z-30 flex h-14 items-center justify-between border-b border-line bg-canvas px-5 lg:hidden">
          <Wordmark />
          <button
            type="button"
            onClick={() => setMenuOpen(true)}
            aria-label="Open navigation"
            aria-expanded={menuOpen}
            aria-controls="mobile-navigation"
            className="grid size-9 place-items-center border border-line bg-surface text-ink"
          >
            <Menu aria-hidden="true" className="size-4" strokeWidth={1.8} />
          </button>
        </header>

        <main className="flex-1 px-5 py-8 sm:px-8 lg:px-12 lg:py-12">
          <div key={location.pathname} className="page-enter mx-auto w-full max-w-[1080px]">
            <Outlet />
          </div>
        </main>
      </div>

      {menuOpen ? (
        <div className="fixed inset-0 z-50 lg:hidden">
          <button
            type="button"
            aria-label="Close navigation"
            onClick={() => setMenuOpen(false)}
            className="absolute inset-0 bg-ink/45"
          />
          <div
            ref={panelRef}
            id="mobile-navigation"
            role="dialog"
            aria-modal="true"
            aria-label="Navigation"
            className="relative flex h-full w-[280px] flex-col border-r border-line bg-canvas p-5 shadow-float"
          >
            <div className="mb-6 flex items-center justify-between">
              <Wordmark />
              <button
                type="button"
                autoFocus
                onClick={() => setMenuOpen(false)}
                aria-label="Close navigation"
                className="grid size-9 place-items-center border border-line bg-surface text-ink"
              >
                <X aria-hidden="true" className="size-4" strokeWidth={1.8} />
              </button>
            </div>
            <SidebarContent onNavigate={() => setMenuOpen(false)} showWordmark={false} />
          </div>
        </div>
      ) : null}
    </div>
  )
}
