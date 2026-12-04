import { NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { useLogout, useMe } from '../hooks/useAuth'
import { activeTab, bottomTabs, tabIsOpen, visibleNav } from '../lib/adminNav'
import { TabIcon } from './TabIcon'
import { Wordmark } from './Wordmark'

export function AdminLayout() {
  const { data: me } = useMe()
  const logout = useLogout()
  const navigate = useNavigate()
  const { pathname } = useLocation()

  if (!me) return null

  const onLogout = () => logout.mutate(undefined, { onSettled: () => navigate('/login', { replace: true }) })
  const current = activeTab(pathname)

  return (
    <div className="flex min-h-dvh flex-col md:flex-row">
      <header className="sticky top-0 z-20 flex items-center justify-center border-b border-line bg-page/95 px-4 pt-[calc(env(safe-area-inset-top)+0.625rem)] pb-2.5 backdrop-blur md:hidden">
        <Wordmark className="h-6" />
      </header>

      <aside className="hidden w-60 shrink-0 flex-col border-r border-line bg-white md:flex">
        <div className="px-6 pt-7 pb-5"><Wordmark className="h-7" /></div>
        <nav className="flex flex-1 flex-col gap-1 px-4">
          {visibleNav(me.permissions).map((item, n, all) => (
            <div key={item.to} className="contents">
              {item.group && all[n - 1]?.group !== item.group && <div className="mt-4 px-3 pb-1 text-xs font-semibold tracking-wider text-stone-500 uppercase">{item.group}</div>}
              <NavLink
                to={item.to}
                className={({ isActive }) => `rounded-lg px-3 py-2 text-sm ${isActive ? 'bg-brand-cream font-semibold text-brand-ink' : 'text-stone-700 hover:bg-page'}`}
              >
                {item.label}
              </NavLink>
            </div>
          ))}
        </nav>
        <div className="border-t border-line px-6 py-4 text-sm">
          <div className="font-medium text-stone-900">{me.displayName}</div>
          <div className="text-stone-500">{me.roles.join(', ')}</div>
          <div className="mt-3 flex gap-4">
            <NavLink to="/admin/account" className="text-brand-gold underline">My account</NavLink>
            <button type="button" onClick={onLogout} className="text-brand-gold underline">Sign out</button>
          </div>
        </div>
      </aside>

      <main className="min-w-0 flex-1 px-4 pt-4 pb-[calc(env(safe-area-inset-bottom)+5.5rem)] md:p-8">
        {me.roles.includes('Owner') && !me.twoFactorEnabled && (
          <p className="mb-6 rounded-xl border border-amber-300 bg-amber-50 p-3 text-sm text-amber-900">
            Protect your Owner account: <NavLink to="/admin/account" className="font-semibold underline">turn on two-step login</NavLink>.
          </p>
        )}
        <Outlet />
      </main>

      <nav aria-label="Main" className="fixed inset-x-0 bottom-0 z-20 grid grid-cols-5 border-t border-line bg-white/95 pb-[env(safe-area-inset-bottom)] backdrop-blur md:hidden">
        {bottomTabs.map((tab) => {
          const body = (
            <>
              <TabIcon name={tab.icon} />
              <span className="text-[11px] leading-none font-semibold">{tab.label}</span>
            </>
          )
          if (!tabIsOpen(tab, me.permissions) || !tab.to) {
            return (
              <span key={tab.label} aria-disabled="true" title={`${tab.label} is coming soon`} className="flex min-h-14 flex-col items-center justify-center gap-1 text-stone-400">
                {body}
                <span className="sr-only">coming soon</span>
              </span>
            )
          }
          const on = current === tab.label
          return (
            <NavLink key={tab.label} to={tab.to} aria-current={on ? 'page' : undefined} className={`relative flex min-h-14 flex-col items-center justify-center gap-1 ${on ? 'text-brand-gold' : 'text-stone-600'}`}>
              {on && <span aria-hidden="true" className="absolute top-0 h-0.5 w-8 rounded-full bg-brand-logo" />}
              {body}
            </NavLink>
          )
        })}
      </nav>
    </div>
  )
}
