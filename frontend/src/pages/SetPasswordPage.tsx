import { useState, type FormEvent } from 'react'
import { useMutation } from '@tanstack/react-query'
import { Link, useSearchParams } from 'react-router-dom'
import { setPassword } from '../api/users'
import { errorMessage } from '../lib/http'

export function SetPasswordPage() {
  const [params] = useSearchParams()
  const [password, setPasswordValue] = useState('')
  const [confirm, setConfirm] = useState('')
  const save = useMutation({ mutationFn: setPassword })
  const mismatch = confirm.length > 0 && confirm !== password

  const onSubmit = (e: FormEvent) => {
    e.preventDefault()
    if (!mismatch) save.mutate({ userId: params.get('u') ?? '', token: params.get('t') ?? '', password })
  }

  return (
    <div className="flex min-h-dvh flex-col items-center justify-center gap-8 bg-page px-5 pt-[env(safe-area-inset-top)] pb-[env(safe-area-inset-bottom)]">
      <img src="/brand/logo-full.png" alt="Forever Sky · Permanent Jewelry" className="w-56" />
      {save.isSuccess ? (
        <div className="w-full max-w-sm space-y-4 rounded-2xl border border-line bg-white p-6 shadow-[0_8px_30px_-12px_rgb(110_79_14/0.18)] sm:p-8">
          <h1 className="text-2xl text-brand-ink">Password saved</h1>
          <p className="text-stone-600">You can now sign in with your email and new password.</p>
          <Link to="/login" className="flex min-h-11 w-full items-center justify-center rounded-lg bg-brand-gold py-2 font-semibold text-white">Go to sign in</Link>
        </div>
      ) : (
        <form onSubmit={onSubmit} className="w-full max-w-sm space-y-4 rounded-2xl border border-line bg-white p-6 shadow-[0_8px_30px_-12px_rgb(110_79_14/0.18)] sm:p-8">
          <h1 className="text-2xl text-brand-ink">Choose your password</h1>
          <p className="text-sm text-stone-600">At least 12 characters. A short sentence is easy to remember and hard to guess.</p>
          <label className="block text-sm">
            <span className="text-stone-600">New password</span>
            <input type="password" autoComplete="new-password" required minLength={12} value={password} onChange={(e) => setPasswordValue(e.target.value)} className="mt-1 w-full min-h-11 rounded-lg border border-line bg-white px-3 py-2 text-base focus:border-brand-gold focus:outline-none" />
          </label>
          <label className="block text-sm">
            <span className="text-stone-600">Type it again</span>
            <input type="password" autoComplete="new-password" required value={confirm} onChange={(e) => setConfirm(e.target.value)} className="mt-1 w-full min-h-11 rounded-lg border border-line bg-white px-3 py-2 text-base focus:border-brand-gold focus:outline-none" />
          </label>
          {mismatch && <p className="text-sm text-red-600">The two passwords don't match.</p>}
          {save.isError && <p role="alert" className="text-sm text-red-600">{errorMessage(save.error)}</p>}
          <button type="submit" disabled={save.isPending || mismatch} className="min-h-11 w-full rounded-lg bg-brand-gold py-2 font-semibold text-white hover:bg-brand-ink disabled:opacity-60">Save password</button>
        </form>
      )}
    </div>
  )
}
