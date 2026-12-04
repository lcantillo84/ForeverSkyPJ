import { useState, type FormEvent } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router-dom'
import { useLogin, useLoginTwoFactor, useMe } from '../hooks/useAuth'
import { ApiError } from '../lib/http'

function errorText(error: unknown, step: 'password' | 'code'): string {
  if (error instanceof ApiError) {
    if (error.status === 401) return step === 'code' ? 'That code is wrong or expired. Try the newest code.' : 'Wrong email or password.'
    if (error.status === 423) return 'Too many attempts. Try again in 15 minutes.'
    if (error.status === 429) return 'Too many attempts. Wait a minute and try again.'
  }
  return 'Something went wrong. Try again.'
}

const input = 'mt-1 w-full rounded-md border border-line px-3 py-2 focus:border-brand-blue focus:outline-none'

export function LoginPage() {
  const { data: me } = useMe()
  const login = useLogin()
  const twoFactor = useLoginTwoFactor()
  const navigate = useNavigate()
  const location = useLocation()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [code, setCode] = useState('')
  const [recovery, setRecovery] = useState(false)
  const needsCode = login.data?.requiresTwoFactor === true

  const from = (location.state as { from?: string } | null)?.from ?? '/admin'
  if (me) return <Navigate to={from} replace />

  const done = (r: { me: unknown }) => {
    if (r.me) navigate(from, { replace: true })
  }

  const onSubmit = (event: FormEvent) => {
    event.preventDefault()
    if (needsCode) twoFactor.mutate({ code, isRecoveryCode: recovery }, { onSuccess: done })
    else login.mutate({ email, password }, { onSuccess: done })
  }

  const error = needsCode ? twoFactor.error : login.error
  const pending = login.isPending || twoFactor.isPending

  return (
    <div className="flex min-h-screen items-center justify-center bg-brand-ice px-4">
      <form onSubmit={onSubmit} className="w-full max-w-sm space-y-4 rounded-2xl bg-white p-8 shadow-sm">
        <h1 className="text-2xl text-brand-navy">{needsCode ? 'Two-step sign in' : 'Admin sign in'}</h1>
        {needsCode ? (
          <>
            <p className="text-sm text-slate-600">{recovery ? 'Enter one of your saved recovery codes.' : 'Enter the 6-digit code from your authenticator app.'}</p>
            <label className="block text-sm">
              <span className="text-slate-600">{recovery ? 'Recovery code' : 'Code'}</span>
              <input autoFocus required autoComplete="one-time-code" inputMode={recovery ? 'text' : 'numeric'} value={code} onChange={(e) => setCode(e.target.value)} className={input} />
            </label>
            <button type="button" onClick={() => { setRecovery(!recovery); setCode('') }} className="text-sm text-brand-blue underline">
              {recovery ? 'Use the authenticator app instead' : 'Lost your phone? Use a recovery code'}
            </button>
          </>
        ) : (
          <>
            <label className="block text-sm">
              <span className="text-slate-600">Email</span>
              <input type="email" autoComplete="username" required value={email} onChange={(e) => setEmail(e.target.value)} className={input} />
            </label>
            <label className="block text-sm">
              <span className="text-slate-600">Password</span>
              <input type="password" autoComplete="current-password" required value={password} onChange={(e) => setPassword(e.target.value)} className={input} />
            </label>
          </>
        )}
        {error && <p className="text-sm text-red-600">{errorText(error, needsCode ? 'code' : 'password')}</p>}
        <button type="submit" disabled={pending} className="w-full rounded-md bg-brand-blue py-2 font-medium text-white hover:bg-brand-navy disabled:opacity-60">
          {pending ? 'Checking…' : needsCode ? 'Verify' : 'Sign in'}
        </button>
      </form>
    </div>
  )
}
