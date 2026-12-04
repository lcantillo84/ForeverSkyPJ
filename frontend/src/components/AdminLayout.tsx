import { Link, NavLink, Outlet, useNavigate } from 'react-router-dom'
import { useLogout, useMe } from '../hooks/useAuth'
import { visibleNav } from '../lib/adminNav'

export function AdminLayout() {
  const { data: me } = useMe()
  const logout = useLogout()
  const navigate = useNavigate()

  if (!me) return null

  const onLogout = () => logout.mutate(undefined, { onSettled: () => navigate('/login', { replace: true }) })

  return (
    <div className="flex min-h-screen flex-col md:flex-row">
      <aside className="flex w-full shrink-0 flex-col bg-brand-navy text-white md:w-60">
        <div className="px-4 pt-4 pb-2 font-display text-xl font-bold md:px-6 md:pt-6">Just Cool It</div>
        <Link to="/" className="mx-4 mb-4 hidden rounded-md px-3 py-2 text-sm text-white/80 no-underline hover:bg-white/10 hover:text-white md:block">← View website</Link>
        <nav className="flex flex-row flex-wrap gap-1 px-4 pb-2 md:flex-1 md:flex-col md:pb-0">
          {visibleNav(me.permissions).map((item, n, all) => (
            <div key={item.to} className="contents">
              {item.group && all[n - 1]?.group !== item.group && <div className="mt-4 hidden px-3 pb-1 text-xs font-semibold tracking-wider text-white/50 uppercase md:block">{item.group}</div>}
              <NavLink
                to={item.to}
                end={item.to === '/admin'}
                className={({ isActive }) =>
                  `flex items-center justify-between rounded-md px-3 py-2 text-sm ${isActive ? 'bg-white/15 font-medium' : 'text-white/80 hover:bg-white/10'}`
                }
              >
                {item.label}
              </NavLink>
            </div>
          ))}
        </nav>
        <div className="flex flex-wrap items-center gap-x-4 border-t border-white/10 px-5 py-3 text-sm md:block md:py-4">
          <div className="font-medium">{me.displayName}</div>
          <div className="hidden text-white/60 md:block">{me.roles.join(', ')}</div>
          <div className="flex gap-4 md:mt-3">
            <NavLink to="/admin/account" className="text-white/80 underline hover:text-white">My account</NavLink>
            <button type="button" onClick={onLogout} className="text-white/80 underline hover:text-white">Sign out</button>
          </div>
        </div>
      </aside>
      <main className="min-w-0 flex-1 p-4 md:p-8">
        {me.roles.includes('Owner') && !me.twoFactorEnabled && (
          <p className="mb-6 rounded-lg border border-amber-300 bg-amber-50 p-3 text-sm text-amber-900">
            Protect your Owner account: <NavLink to="/admin/account" className="font-semibold underline">turn on two-step login</NavLink>.
          </p>
        )}
        <Outlet />
      </main>
    </div>
  )
}
