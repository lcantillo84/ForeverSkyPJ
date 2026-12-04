import { useState, type FormEvent } from 'react'
import { useQuery } from '@tanstack/react-query'
import { accountKeys, fetchAudit } from '../../api/auth'
import { roles, type PasswordLink, type Role, type UserSummary } from '../../api/users'
import { useMe } from '../../hooks/useAuth'
import { useCreateUser, useDeleteUser, useResetPassword, useUpdateUser, useUsers } from '../../hooks/useUsers'
import { errorMessage } from '../../lib/http'

const input = 'mt-1 w-full rounded-md border border-line bg-white px-3 py-2 focus:border-brand-blue focus:outline-none'
const button = 'min-h-10 rounded-lg px-4 text-sm font-semibold'

function status(u: UserSummary) {
  if (!u.isActive) return { label: 'Disabled', style: 'bg-slate-100 text-slate-600' }
  if (!u.hasPassword) return { label: 'Invited', style: 'bg-amber-50 text-amber-800' }
  return { label: 'Active', style: 'bg-green-50 text-green-800' }
}

function LinkBox({ result, onClose }: { result: PasswordLink; onClose: () => void }) {
  const [copied, setCopied] = useState(false)
  const copy = () => navigator.clipboard.writeText(result.link).then(() => setCopied(true), () => setCopied(false))
  return (
    <section role="status" className="flex flex-col gap-3 rounded-2xl border border-brand-blue bg-brand-ice p-5">
      <h2 className="text-lg text-brand-navy">Send this link to {result.user.displayName}</h2>
      <p className="text-sm">They open it and choose their own password. It works <strong>once</strong> and expires in <strong>24 hours</strong>. It is shown only now.</p>
      <input readOnly value={result.link} onFocus={(e) => e.target.select()} aria-label="Set-password link" className={`${input} font-mono text-xs`} />
      <div className="flex gap-2">
        <button type="button" onClick={copy} className={`${button} bg-brand-blue text-white`}>{copied ? 'Copied' : 'Copy link'}</button>
        <button type="button" onClick={onClose} className={`${button} border border-line bg-white`}>Done</button>
      </div>
    </section>
  )
}

function Activity() {
  const { data } = useQuery({ queryKey: accountKeys.audit, queryFn: fetchAudit, staleTime: 30_000 })
  if (!data?.length) return null
  return (
    <section className="flex flex-col gap-3">
      <h2 className="text-lg text-brand-navy">Recent activity</h2>
      <ul className="max-h-96 overflow-y-auto rounded-2xl border border-line bg-white text-sm">
        {data.map((e, i) => (
          <li key={i} className="grid gap-x-4 border-t border-line px-5 py-2.5 first:border-t-0 sm:grid-cols-[150px_1fr_1fr]">
            <span className="tabular-nums text-slate-500">{new Date(e.at).toLocaleString('en-US', { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' })}</span>
            <span>{e.action}{e.target && <span className="text-slate-500"> · {e.target}</span>}</span>
            <span className="truncate text-slate-500">{e.actor}</span>
          </li>
        ))}
      </ul>
    </section>
  )
}

function UserRow({ user, isMe, onLink }: { user: UserSummary; isMe: boolean; onLink: (r: PasswordLink) => void }) {
  const [mode, setMode] = useState<'view' | 'edit' | 'delete'>('view')
  const [name, setName] = useState(user.displayName)
  const [role, setRole] = useState<Role>(user.roles[0] ?? 'Viewer')
  const [active, setActive] = useState(user.isActive)
  const update = useUpdateUser()
  const reset = useResetPassword()
  const remove = useDeleteUser()
  const error = update.error ?? reset.error ?? remove.error
  const s = status(user)

  const save = (e: FormEvent) => {
    e.preventDefault()
    update.mutate({ id: user.id, displayName: name, role, isActive: active }, { onSuccess: () => setMode('view') })
  }

  return (
    <li className="flex flex-col gap-3 border-t border-line px-5 py-4 first:border-t-0">
      {mode === 'edit' ? (
        <form onSubmit={save} className="grid items-end gap-3 sm:grid-cols-[1fr_160px_auto_auto]">
          <label className="text-sm">Name<input value={name} onChange={(e) => setName(e.target.value)} required className={input} /></label>
          <label className="text-sm">Role
            <select value={role} onChange={(e) => setRole(e.target.value as Role)} className={input}>{roles.map((r) => <option key={r}>{r}</option>)}</select>
          </label>
          <label className="flex min-h-10 items-center gap-2 text-sm"><input type="checkbox" checked={active} disabled={isMe} onChange={(e) => setActive(e.target.checked)} />Active</label>
          <div className="flex gap-2">
            <button type="submit" disabled={update.isPending} className={`${button} bg-brand-blue text-white`}>Save</button>
            <button type="button" onClick={() => setMode('view')} className={`${button} border border-line`}>Cancel</button>
          </div>
        </form>
      ) : (
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="flex min-w-0 flex-col">
            <span className="font-semibold">{user.displayName}{isMe && <span className="font-normal text-slate-500"> (you)</span>}</span>
            <span className="truncate text-sm text-slate-500">{user.email}</span>
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <span className="text-sm text-slate-600">{user.roles.join(', ')}</span>
            <span className={`rounded-full px-2.5 py-0.5 text-xs font-semibold ${s.style}`}>{s.label}</span>
            {mode === 'delete' ? (
              <>
                <span className="text-sm font-semibold text-red-700">Delete {user.displayName}?</span>
                <button type="button" onClick={() => remove.mutate(user.id)} disabled={remove.isPending} className={`${button} bg-red-600 text-white`}>Delete</button>
                <button type="button" onClick={() => setMode('view')} className={`${button} border border-line`}>Cancel</button>
              </>
            ) : (
              <>
                <button type="button" onClick={() => setMode('edit')} className={`${button} border border-line bg-white`}>Edit</button>
                <button type="button" onClick={() => reset.mutate(user.id, { onSuccess: onLink })} disabled={reset.isPending} className={`${button} border border-line bg-white`}>Reset password</button>
                {!isMe && <button type="button" onClick={() => setMode('delete')} className={`${button} border border-line bg-white text-red-700`}>Delete</button>}
              </>
            )}
          </div>
        </div>
      )}
      {error && <p role="alert" className="text-sm text-red-700">{errorMessage(error)}</p>}
    </li>
  )
}

export function UsersPage() {
  const { data: users, isPending, isError } = useUsers()
  const { data: me } = useMe()
  const create = useCreateUser()
  const [adding, setAdding] = useState(false)
  const [link, setLink] = useState<PasswordLink | null>(null)
  const [form, setForm] = useState({ displayName: '', email: '', role: 'Viewer' as Role })

  const add = (e: FormEvent) => {
    e.preventDefault()
    create.mutate(form, {
      onSuccess: (r) => {
        setLink(r)
        setAdding(false)
        setForm({ displayName: '', email: '', role: 'Viewer' })
      },
    })
  }

  return (
    <div className="flex max-w-5xl flex-col gap-6">
      <header className="flex flex-wrap items-end justify-between gap-4">
        <div className="flex flex-col gap-1.5">
          <span className="text-xs font-semibold tracking-wider text-brand-blue uppercase">Owner only</span>
          <h1 className="text-3xl text-brand-navy">Users</h1>
          <p className="text-slate-600">New people get a one-time link to choose their own password. Nobody's password is ever shown or shared.</p>
        </div>
        {!adding && <button type="button" onClick={() => setAdding(true)} className="min-h-11 rounded-lg bg-brand-blue px-5 font-semibold text-white hover:bg-brand-navy">Add user</button>}
      </header>

      {link && <LinkBox result={link} onClose={() => setLink(null)} />}

      {adding && (
        <form onSubmit={add} className="grid items-end gap-3 rounded-2xl border border-line bg-white p-5 sm:grid-cols-[1fr_1fr_160px_auto]">
          <label className="text-sm">Name<input value={form.displayName} onChange={(e) => setForm({ ...form, displayName: e.target.value })} required className={input} /></label>
          <label className="text-sm">Email<input type="email" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} required className={input} /></label>
          <label className="text-sm">Role
            <select value={form.role} onChange={(e) => setForm({ ...form, role: e.target.value as Role })} className={input}>{roles.map((r) => <option key={r}>{r}</option>)}</select>
          </label>
          <div className="flex gap-2">
            <button type="submit" disabled={create.isPending} className={`${button} bg-brand-blue text-white`}>Create</button>
            <button type="button" onClick={() => setAdding(false)} className={`${button} border border-line`}>Cancel</button>
          </div>
          {create.isError && <p role="alert" className="text-sm text-red-700 sm:col-span-4">{errorMessage(create.error)}</p>}
        </form>
      )}

      {isPending && <p className="text-slate-500">Loading…</p>}
      {isError && <p className="text-red-600">Could not load users.</p>}
      {users && (
        <ul className="rounded-2xl border border-line bg-white">
          {users.map((u) => <UserRow key={u.id} user={u} isMe={u.email === me?.email} onLink={setLink} />)}
        </ul>
      )}

      <Activity />
    </div>
  )
}
