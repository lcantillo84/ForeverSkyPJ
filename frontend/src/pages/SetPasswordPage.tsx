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
    <div className="flex min-h-screen items-center justify-center bg-brand-ice px-4">
      {save.isSuccess ? (
        <div className="w-full max-w-sm space-y-4 rounded-2xl bg-white p-8 shadow-sm">
          <h1 className="text-2xl text-brand-navy">Password saved</h1>
          <p className="text-slate-600">You can now sign in with your email and new password.</p>
          <Link to="/login" className="block w-full rounded-md bg-brand-blue py-2 text-center font-medium text-white">Go to sign in</Link>
        </div>
      ) : (
        <form onSubmit={onSubmit} className="w-full max-w-sm space-y-4 rounded-2xl bg-white p-8 shadow-sm">
          <h1 className="text-2xl text-brand-navy">Choose your password</h1>
          <p className="text-sm text-slate-600">At least 12 characters. A short sentence is easy to remember and hard to guess.</p>
          <label className="block text-sm">
            <span className="text-slate-600">New password</span>
            <input type="password" autoComplete="new-password" required minLength={12} value={password} onChange={(e) => setPasswordValue(e.target.value)} className="mt-1 w-full rounded-md border border-line px-3 py-2 focus:border-brand-blue focus:outline-none" />
          </label>
          <label className="block text-sm">
            <span className="text-slate-600">Type it again</span>
            <input type="password" autoComplete="new-password" required value={confirm} onChange={(e) => setConfirm(e.target.value)} className="mt-1 w-full rounded-md border border-line px-3 py-2 focus:border-brand-blue focus:outline-none" />
          </label>
          {mismatch && <p className="text-sm text-red-600">The two passwords don't match.</p>}
          {save.isError && <p role="alert" className="text-sm text-red-600">{errorMessage(save.error)}</p>}
          <button type="submit" disabled={save.isPending || mismatch} className="w-full rounded-md bg-brand-blue py-2 font-medium text-white hover:bg-brand-navy disabled:opacity-60">Save password</button>
        </form>
      )}
    </div>
  )
}
