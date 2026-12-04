import { Link, useNavigate } from 'react-router-dom'
import { useLogout, useMe } from '../../hooks/useAuth'
import { moreNav } from '../../lib/adminNav'

const row = 'flex min-h-13 items-center justify-between px-4 text-[15px] text-stone-900 no-underline'

export function MorePage() {
  const { data: me } = useMe()
  const logout = useLogout()
  const navigate = useNavigate()

  if (!me) return null

  const onLogout = () => logout.mutate(undefined, { onSettled: () => navigate('/login', { replace: true }) })

  return (
    <div className="mx-auto flex max-w-xl flex-col gap-5">
      <h1 className="text-3xl text-brand-ink">More</h1>
      <ul className="divide-y divide-line overflow-hidden rounded-2xl border border-line bg-white">
        {moreNav(me.permissions).map((item) => (
          <li key={item.to}><Link to={item.to} className={row}>{item.label}<span aria-hidden="true" className="text-brand-logo">›</span></Link></li>
        ))}
        <li><Link to="/admin/account" className={row}>My account<span aria-hidden="true" className="text-brand-logo">›</span></Link></li>
      </ul>
      <p className="px-1 text-sm text-stone-500">Today, Sell and Clients are coming soon.</p>
      <div className="flex items-center justify-between rounded-2xl border border-line bg-white px-4 py-3">
        <span className="flex flex-col">
          <span className="font-medium text-stone-900">{me.displayName}</span>
          <span className="text-sm text-stone-500">{me.roles.join(', ')}</span>
        </span>
        <button type="button" onClick={onLogout} className="min-h-11 rounded-lg border border-line px-4 font-semibold text-brand-gold">Sign out</button>
      </div>
    </div>
  )
}
