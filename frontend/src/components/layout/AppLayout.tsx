import { useEffect, useState } from 'react'
import { Link, NavLink, Outlet, useLocation } from 'react-router-dom'
import {
  Bell,
  Bookmark,
  Boxes,
  Building2,
  CalendarClock,
  CalendarDays,
  ClipboardCheck,
  ClipboardList,
  Copy,
  Database,
  FileBarChart,
  History,
  KeyRound,
  Laptop,
  Languages,
  Mail,
  LayoutDashboard,
  LogOut,
  Menu,
  Moon,
  QrCode,
  ScanLine,
  Settings,
  ShieldCheck,
  SlidersHorizontal,
  Store,
  Sun,
  Truck,
  Users,
  Webhook,
  X
} from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { useAuth } from '../../context/AuthContext'
import { useTheme } from '../../context/ThemeContext'
import { useUnreadNotificationCount } from '../../hooks/useNotifications'
import i18n, { LANGUAGE_KEY } from '../../i18n'
import type { UserRole } from '../../types'

const YEAR = new Date().getFullYear()

interface NavItem {
  to: string
  labelKey: string
  icon: typeof LayoutDashboard
  roles?: UserRole[]
}

const navItems: NavItem[] = [
  { to: '/dashboard', labelKey: 'nav.dashboard', icon: LayoutDashboard, roles: ['SuperAdmin', 'ITManager'] },
  { to: '/assets', labelKey: 'nav.assets', icon: Boxes },
  { to: '/my-assets', labelKey: 'nav.myAssets', icon: Laptop },
  { to: '/scan', labelKey: 'nav.scan', icon: QrCode, roles: ['ITManager', 'SuperAdmin'] },
  { to: '/kiosk', labelKey: 'nav.kiosk', icon: Store, roles: ['ITManager', 'SuperAdmin'] },
  { to: '/duplicates', labelKey: 'nav.duplicates', icon: Copy, roles: ['ITManager', 'SuperAdmin'] },
  { to: '/audit', labelKey: 'nav.activityLog', icon: History, roles: ['SuperAdmin', 'ITManager'] },
  { to: '/audit-campaigns', labelKey: 'nav.campaigns', icon: ClipboardCheck, roles: ['SuperAdmin', 'ITManager'] },
  { to: '/asset-requests', labelKey: 'nav.requests', icon: ClipboardList },
  { to: '/notifications', labelKey: 'nav.notifications', icon: Bell },
  { to: '/locations', labelKey: 'nav.locations', icon: Building2, roles: ['SuperAdmin', 'ITManager'] },
  { to: '/departments', labelKey: 'nav.departments', icon: Users, roles: ['SuperAdmin', 'ITManager'] },
  { to: '/vendors', labelKey: 'nav.vendors', icon: Truck, roles: ['SuperAdmin', 'ITManager'] },
  { to: '/maintenance-schedules', labelKey: 'nav.maintenance', icon: CalendarClock, roles: ['SuperAdmin', 'ITManager'] },
  { to: '/maintenance-calendar', labelKey: 'nav.maintenanceCalendar', icon: CalendarDays, roles: ['SuperAdmin', 'ITManager'] },
  { to: '/reports', labelKey: 'nav.reports', icon: FileBarChart, roles: ['SuperAdmin', 'ITManager'] },
  { to: '/scheduled-reports', labelKey: 'nav.scheduledReports', icon: Mail, roles: ['SuperAdmin', 'ITManager'] },
  { to: '/saved-views', labelKey: 'nav.savedViews', icon: Bookmark },
  { to: '/team', labelKey: 'nav.team', icon: Users, roles: ['SuperAdmin'] },
  { to: '/custom-fields', labelKey: 'nav.customFields', icon: SlidersHorizontal, roles: ['SuperAdmin'] },
  { to: '/api-keys', labelKey: 'nav.apiKeys', icon: KeyRound, roles: ['SuperAdmin'] },
  { to: '/webhooks', labelKey: 'nav.webhooks', icon: Webhook, roles: ['SuperAdmin'] },
  { to: '/escalations', labelKey: 'nav.escalations', icon: CalendarClock, roles: ['ITManager', 'SuperAdmin'] },
  { to: '/hris-sync', labelKey: 'nav.hrisSync', icon: Users, roles: ['SuperAdmin'] },
  { to: '/security', labelKey: 'nav.security', icon: ShieldCheck, roles: ['SuperAdmin'] },
  { to: '/privacy-settings', labelKey: 'nav.privacySettings', icon: Database, roles: ['SuperAdmin'] },
  { to: '/admin-settings', labelKey: 'nav.adminSettings', icon: Settings, roles: ['SuperAdmin'] }
]

export function AppLayout() {
  const [mobileOpen, setMobileOpen] = useState(false)
  const { user, logout, hasRole } = useAuth()
  const { t } = useTranslation()
  const { theme, toggleTheme } = useTheme()
  const { data: unread } = useUnreadNotificationCount()
  const location = useLocation()

  useEffect(() => setMobileOpen(false), [location.pathname])

  const visibleItems = navItems.filter((item) => !item.roles || hasRole(...item.roles))
  const unreadCount = unread?.count ?? 0

  const changeLanguage = () => {
    const next = i18n.language === 'bn' ? 'en' : 'bn'
    void i18n.changeLanguage(next)
    try {
      localStorage.setItem(LANGUAGE_KEY, next)
    } catch {
      // Ignore storage failures; the current session still switches.
    }
  }

  const navList = (
    <nav className="flex flex-col gap-1 px-3 py-4">
      {visibleItems.map((item) => (
        <NavLink
          key={item.to}
          to={item.to}
          className={({ isActive }) =>
            `flex items-center gap-3 rounded-lg px-3 py-2.5 text-sm font-medium transition ${
              isActive
                ? 'bg-brand-50 dark:bg-brand-900/40 text-brand-700 dark:bg-brand-900/40 dark:text-brand-200'
                : 'text-slate-600 dark:text-slate-300 hover:bg-slate-100 dark:bg-slate-700 hover:text-slate-900 dark:text-slate-300 dark:hover:bg-slate-800 dark:hover:text-slate-100'
            }`
          }
        >
          <item.icon className="h-5 w-5 shrink-0" />
          {t(item.labelKey)}
          {item.to === '/notifications' && unreadCount > 0 && (
            <span className="ml-auto rounded-full bg-brand-600 px-2 py-0.5 text-[10px] font-bold text-white">{unreadCount}</span>
          )}
        </NavLink>
      ))}
    </nav>
  )

  const brand = (
    <div className="flex h-16 items-center gap-2.5 border-b border-slate-200 dark:border-slate-700 px-5 dark:border-slate-700">
      <div className="flex h-9 w-9 items-center justify-center rounded-lg bg-brand-600 text-white">
        <ScanLine className="h-5 w-5" />
      </div>
      <div className="leading-tight">
        <p className="text-sm font-bold text-slate-900 dark:text-slate-100">AssetTag BD</p>
        <p className="text-[11px] text-slate-500 dark:text-slate-400">{t('nav.assets')} tracking</p>
      </div>
    </div>
  )

  const signOutButton = (className: string) => (
    <button type="button" onClick={logout} className={className}>
      <LogOut className="h-5 w-5" />
      {t('nav.signOut')}
    </button>
  )

  const utilityButtons = (
    <div className="flex items-center gap-1">
      <button
        type="button"
        onClick={changeLanguage}
        className="inline-flex items-center gap-1 rounded-lg p-2 text-xs font-semibold text-slate-500 dark:text-slate-400 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-slate-800"
        aria-label="Switch language"
        title="Switch language"
      >
        <Languages className="h-4 w-4" /> {i18n.language === 'bn' ? 'BN' : 'EN'}
      </button>
      <button
        type="button"
        onClick={toggleTheme}
        className="rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-slate-800"
        aria-label="Toggle dark mode"
        title="Toggle dark mode"
      >
        {theme === 'dark' ? <Sun className="h-5 w-5" /> : <Moon className="h-5 w-5" />}
      </button>
    </div>
  )

  return (
    <div className="min-h-screen bg-slate-50 dark:bg-slate-950">
      {/* Desktop sidebar */}
      <aside className="fixed inset-y-0 left-0 z-30 hidden w-60 flex-col border-r border-slate-200 dark:border-slate-700 bg-white dark:border-slate-700 dark:bg-slate-900 lg:flex">
        {brand}
        <div className="flex-1 overflow-y-auto">{navList}</div>
        <div className="border-t border-slate-200 dark:border-slate-700 p-3 dark:border-slate-700">
          {utilityButtons}
          {signOutButton('mt-1 flex w-full items-center gap-3 rounded-lg px-3 py-2.5 text-sm font-medium text-slate-600 dark:text-slate-300 transition hover:bg-red-50 dark:bg-red-900/20 hover:text-red-600 dark:text-slate-300 dark:hover:bg-red-900/30')}
        </div>
      </aside>

      {/* Mobile drawer */}
      {mobileOpen && (
        <div className="fixed inset-0 z-40 lg:hidden">
          <button
            type="button"
            aria-label="Close navigation"
            className="absolute inset-0 bg-slate-900/50"
            onClick={() => setMobileOpen(false)}
          />
          <aside className="absolute inset-y-0 left-0 flex w-72 flex-col bg-white dark:bg-slate-800 shadow-xl dark:bg-slate-900">
            <div className="flex items-center justify-between pr-3">{brand}</div>
            <div className="flex-1 overflow-y-auto">{navList}</div>
            <div className="border-t border-slate-200 dark:border-slate-700 p-3 dark:border-slate-700">
              {utilityButtons}
              {signOutButton('mt-1 flex w-full items-center gap-3 rounded-lg px-3 py-2.5 text-sm font-medium text-slate-600 dark:text-slate-300 hover:bg-red-50 dark:bg-red-900/20 hover:text-red-600 dark:text-slate-300')}
            </div>
          </aside>
        </div>
      )}

      {/* Content */}
      <div className="lg:pl-60">
        <header className="sticky top-0 z-20 flex h-16 items-center justify-between border-b border-slate-200 dark:border-slate-700 bg-white/90 px-4 backdrop-blur dark:border-slate-700 dark:bg-slate-900/90 sm:px-6">
          <button
            type="button"
            className="rounded-lg p-2 text-slate-600 dark:text-slate-300 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-slate-800 lg:hidden"
            aria-label={mobileOpen ? 'Close navigation' : 'Open navigation'}
            onClick={() => setMobileOpen((open) => !open)}
          >
            {mobileOpen ? <X className="h-6 w-6" /> : <Menu className="h-6 w-6" />}
          </button>

          <div className="hidden sm:block">
            <p className="text-sm font-semibold text-slate-800 dark:text-slate-100">{user?.fullName}</p>
            <p className="text-xs text-slate-500 dark:text-slate-400">{user ? t(`role.${user.role}`) : ''}</p>
          </div>

          <div className="ml-auto flex items-center gap-2">
            <NavLink
              to="/notifications"
              className="relative rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-slate-800"
              aria-label={t('nav.notifications')}
            >
              <Bell className="h-5 w-5" />
              {unreadCount > 0 && (
                <span className="absolute -right-0.5 -top-0.5 flex h-4 min-w-4 items-center justify-center rounded-full bg-red-500 px-1 text-[10px] font-bold text-white">
                  {unreadCount > 9 ? '9+' : unreadCount}
                </span>
              )}
            </NavLink>
            <div className="hidden h-9 w-9 items-center justify-center rounded-full bg-brand-100 text-sm font-bold text-brand-700 dark:bg-brand-900/40 dark:text-brand-200 sm:flex">
              {user?.fullName.charAt(0).toUpperCase()}
            </div>
            <button
              type="button"
              onClick={logout}
              className="rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-slate-100 dark:bg-slate-700 hover:text-red-600 dark:text-slate-300 dark:hover:bg-slate-800 lg:hidden"
              aria-label={t('nav.signOut')}
            >
              <LogOut className="h-5 w-5" />
            </button>
          </div>
        </header>

        <main className="mx-auto w-full max-w-7xl px-4 py-6 sm:px-6 lg:px-8">
          <Outlet />
          <footer className="mt-10 flex flex-wrap items-center gap-x-4 gap-y-2 border-t border-slate-200 pt-4 text-xs text-slate-500 dark:border-slate-700 dark:text-slate-400">
            <span>© {YEAR} AssetTag BD</span>
            <Link to="/privacy" className="hover:text-brand-600 hover:underline dark:hover:text-brand-300">{t('legal.privacy.title')}</Link>
            <Link to="/terms" className="hover:text-brand-600 hover:underline dark:hover:text-brand-300">{t('legal.terms.title')}</Link>
          </footer>
        </main>
      </div>
    </div>
  )
}
