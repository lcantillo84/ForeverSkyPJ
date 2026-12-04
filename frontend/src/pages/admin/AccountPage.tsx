import { useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import qrcode from 'qrcode-generator'
import { accountKeys, authKeys, changePassword, disableTwoFactor, enableTwoFactor, fetchTwoFactor } from '../../api/auth'
import { useMe } from '../../hooks/useAuth'
import { errorMessage } from '../../lib/http'

const input = 'mt-1 w-full rounded-md border border-line bg-white px-3 py-2 focus:border-brand-blue focus:outline-none'
const button = 'min-h-11 rounded-lg bg-brand-blue px-5 font-semibold text-white disabled:opacity-60'
const card = 'flex flex-col gap-4 rounded-2xl border border-line bg-white p-6'

function qrImage(text: string) {
  const qr = qrcode(0, 'M')
  qr.addData(text)
  qr.make()
  return qr.createDataURL(5, 2)
}

function PasswordCard() {
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const save = useMutation({ mutationFn: changePassword, onSuccess: () => { setCurrent(''); setNext('') } })
  const onSubmit = (e: FormEvent) => {
    e.preventDefault()
    save.mutate({ currentPassword: current, newPassword: next })
  }
  return (
    <form onSubmit={onSubmit} className={card}>
      <h2 className="text-lg text-brand-navy">Change my password</h2>
      <label className="text-sm">Current password<input type="password" autoComplete="current-password" required value={current} onChange={(e) => setCurrent(e.target.value)} className={input} /></label>
      <label className="text-sm">New password (12+ characters)<input type="password" autoComplete="new-password" required minLength={12} value={next} onChange={(e) => setNext(e.target.value)} className={input} /></label>
      {save.isError && <p role="alert" className="text-sm text-red-700">{errorMessage(save.error)}</p>}
      {save.isSuccess && <p role="status" className="text-sm text-green-800">Password changed. Other devices are signed out.</p>}
      <div><button type="submit" disabled={save.isPending} className={button}>Save new password</button></div>
    </form>
  )
}

function TwoFactorCard() {
  const queryClient = useQueryClient()
  const status = useQuery({ queryKey: accountKeys.twoFactor, queryFn: fetchTwoFactor, staleTime: 0 })
  const [code, setCode] = useState('')
  const [password, setPassword] = useState('')
  const refresh = () => {
    queryClient.invalidateQueries({ queryKey: accountKeys.twoFactor })
    queryClient.invalidateQueries({ queryKey: authKeys.me })
  }
  const enable = useMutation({ mutationFn: enableTwoFactor, onSuccess: refresh })
  const disable = useMutation({ mutationFn: disableTwoFactor, onSuccess: () => { setPassword(''); enable.reset(); refresh() } })
  const s = status.data

  return (
    <section className={card}>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-lg text-brand-navy">Two-step login</h2>
        {s && <span className={`rounded-full px-2.5 py-0.5 text-xs font-semibold ${s.enabled ? 'bg-green-50 text-green-800' : 'bg-amber-50 text-amber-800'}`}>{s.enabled ? 'On' : 'Off'}</span>}
      </div>
      {enable.data && (
        <div role="status" className="flex flex-col gap-2 rounded-xl border border-brand-blue bg-brand-ice p-4">
          <strong className="text-brand-navy">Save these recovery codes now</strong>
          <p className="text-sm">Each one works once if you lose your phone. They won't be shown again.</p>
          <ul className="grid grid-cols-2 gap-1 font-mono text-sm">{enable.data.recoveryCodes.map((c) => <li key={c}>{c}</li>)}</ul>
        </div>
      )}
      {s && !s.enabled && s.authenticatorUri && (
        <form onSubmit={(e) => { e.preventDefault(); enable.mutate(code) }} className="flex flex-col gap-3">
          <p className="text-sm text-slate-600">1. Open an authenticator app (Google Authenticator, Microsoft Authenticator, 1Password…) and scan this code.</p>
          <img src={qrImage(s.authenticatorUri)} alt="QR code for your authenticator app" className="h-44 w-44 rounded-lg border border-line" />
          <p className="text-xs text-slate-500">Can't scan? Enter this key: <span className="font-mono">{s.sharedKey}</span></p>
          <label className="text-sm">2. Type the 6-digit code it shows<input inputMode="numeric" autoComplete="one-time-code" required value={code} onChange={(e) => setCode(e.target.value)} className={`${input} max-w-48`} /></label>
          {enable.isError && <p role="alert" className="text-sm text-red-700">{errorMessage(enable.error)}</p>}
          <div><button type="submit" disabled={enable.isPending} className={button}>Turn on</button></div>
        </form>
      )}
      {s?.enabled && (
        <form onSubmit={(e) => { e.preventDefault(); disable.mutate(password) }} className="flex flex-col gap-3">
          <p className="text-sm text-slate-600">Sign-in asks for a code from your phone. {s.recoveryCodesLeft} recovery codes left.</p>
          <label className="text-sm">Password to turn it off<input type="password" autoComplete="current-password" required value={password} onChange={(e) => setPassword(e.target.value)} className={`${input} max-w-xs`} /></label>
          {disable.isError && <p role="alert" className="text-sm text-red-700">{errorMessage(disable.error)}</p>}
          <div><button type="submit" disabled={disable.isPending} className="min-h-11 rounded-lg border border-line px-5 font-semibold text-red-700">Turn off</button></div>
        </form>
      )}
    </section>
  )
}

export function AccountPage() {
  const { data: me } = useMe()
  return (
    <div className="flex max-w-2xl flex-col gap-6">
      <header className="flex flex-col gap-1.5">
        <span className="text-xs font-semibold tracking-wider text-brand-blue uppercase">{me?.email}</span>
        <h1 className="text-3xl text-brand-navy">My account</h1>
      </header>
      <TwoFactorCard />
      <PasswordCard />
    </div>
  )
}
