import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import type { SocialPost } from '../../api/social'
import { useApprovePost, useMovePost, useSocialChannels } from '../../hooks/useSocial'
import { errorMessage } from '../../lib/http'
import { aims, approvedNote, channelNames, dueLabel, etParts, guideStatus, slotIso, slotOf, slotOpen, slots, todayIso, weekDays } from '../../lib/social'

const button = 'min-h-11 rounded-[10px] px-4 text-[15px] font-semibold disabled:opacity-60'
const short: Record<string, string> = { instagram: 'IG', tiktok: 'TT', facebook: 'f' }
const chColor: Record<string, string> = { instagram: 'bg-[#fdeaf3] text-[#9d174d]', tiktok: 'bg-stone-900 text-white', facebook: 'bg-[#e7f0fe] text-[#1d4ed8]' }
const tone = { ok: 'bg-[#e3f4ea] text-[#0f5132]', low: 'bg-[#fff4d6] text-[#5c3b00]', warn: 'bg-[#fff1e6] text-[#7c2d12]' }
const look: Record<SocialPost['status'], { label: string; chip: string; tag: string }> = {
  Draft: { label: 'Needs your OK', chip: 'bg-[#fff4d6] border-[#e0a800] cursor-grab', tag: 'bg-[#ffe08a] text-[#5c3b00]' },
  Approved: { label: 'Approved · waiting', chip: 'bg-[#f1f7ee] border-[#6b9b4f] cursor-grab', tag: 'bg-[#4d7a35] text-white' },
  Scheduled: { label: 'In Buffer', chip: 'bg-[#e3f4ea] border-[#1f8a4c] cursor-grab', tag: 'bg-[#1f8a4c] text-white' },
  Posted: { label: 'Posted', chip: 'bg-stone-100 border-stone-400 text-stone-700 cursor-not-allowed', tag: 'bg-stone-600 text-white' },
  Failed: { label: 'Failed', chip: 'bg-[#fbe7ee] border-[#8f1d3f] text-stone-700 cursor-not-allowed', tag: 'bg-[#8f1d3f] text-white' },
  Rejected: { label: 'Rejected', chip: '', tag: '' },
}
const legend = [['Needs your OK', 'bg-[#fff4d6] border-[#e0a800]'], ['Approved · waiting for a Buffer spot', 'bg-[#f1f7ee] border-[#6b9b4f]'], ['In Buffer · posts on time', 'bg-[#e3f4ea] border-[#1f8a4c]'], ['Posted · locked', 'bg-stone-100 border-stone-400']]
const canMove = (p: SocialPost) => p.status === 'Draft' || p.status === 'Approved' || p.status === 'Scheduled'
const dayName = (iso: string, opts: Intl.DateTimeFormatOptions) => new Date(`${iso}T00:00:00Z`).toLocaleDateString('en-US', { timeZone: 'UTC', ...opts })
const timeName = (hour: number) => `${hour % 12 || 12}:00 ${hour < 12 ? 'AM' : 'PM'}`

function Guide({ posts }: { posts: SocialPost[] }) {
  const { data } = useSocialChannels()
  return (
    <section aria-label="How often we post" className="grid grid-cols-[repeat(auto-fit,minmax(240px,1fr))] gap-3">
      {aims.map((a) => {
        const planned = posts.filter((p) => p.status !== 'Failed' && p.channels.includes(a.channel)).length
        const waiting = data?.waiting?.[a.channel] ?? 0
        const held = data?.held?.[a.channel] ?? 0
        const status = guideStatus(planned, a, held)
        return (
          <div key={a.channel} className="flex flex-col gap-1.5 rounded-[14px] border border-line bg-white px-4 py-3.5">
            <div className="flex items-center justify-between gap-2">
              <span className="flex items-center gap-2 text-base font-bold"><span className={`rounded-md px-1.5 py-px text-[11px] font-bold ${chColor[a.channel]}`}>{short[a.channel]}</span>{channelNames[a.channel]}</span>
              <span className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${tone[status.tone]}`}>{status.text}</span>
            </div>
            <span className="text-sm text-stone-700"><strong>Aim:</strong> {a.aim}</span>
            <span className="text-sm text-stone-700"><strong>Best time:</strong> {a.best}</span>
            <span className="text-[13px] text-stone-500">This week: {planned} planned · In Buffer: {waiting} · Waiting in the app: {held}</span>
          </div>
        )
      })}
    </section>
  )
}

export function Board({ week, posts }: { week: string; posts: SocialPost[] }) {
  const move = useMovePost()
  const approve = useApprovePost()
  const [selected, setSelected] = useState<string | null>(null)
  const [over, setOver] = useState<string | null>(null)
  const [msg, setMsg] = useState<{ text: string; error?: boolean } | null>(null)
  const shown = posts.filter((p) => p.status !== 'Rejected')
  const sel = shown.find((p) => p.id === selected) ?? null
  const today = todayIso()

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') { setSelected(null); setMsg(null) } }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [])

  const fail = (e: unknown) => setMsg({ text: errorMessage(e), error: true })

  const pick = (p: SocialPost) => {
    if (!canMove(p)) { setSelected(null); setMsg({ text: p.status === 'Posted' ? 'Already posted. It can’t move.' : 'This post failed. It can’t move.' }); return }
    setSelected(selected === p.id ? null : p.id)
    setMsg(null)
  }

  const moveTo = (id: string | null, day: string, slot: number) => {
    setOver(null)
    const p = shown.find((x) => x.id === id)
    if (!p || !canMove(p)) return
    if (etParts(p.dueAt).date === day && slotOf(p.dueAt) === slot) return
    if (!slotOpen(day, slot)) { setMsg({ text: 'That time has passed or is less than 10 minutes away. Pick a later spot.', error: true }); return }
    setMsg({ text: 'Moving…' })
    move.mutate({ id: p.id, dueAt: slotIso(day, slot) }, {
      onSuccess: (r) => { setSelected(null); setMsg({ text: `Moved to ${dueLabel(r.dueAt)}. ${r.status === 'Scheduled' ? 'Buffer was updated.' : r.status === 'Approved' ? 'Still approved.' : 'Still needs your OK.'}` }) },
      onError: fail,
    })
  }

  const doApprove = (p: SocialPost) => approve.mutate(p.id, {
    onSuccess: (r) => { setSelected(null); setMsg({ text: approvedNote(r), error: Boolean(r.error) }) },
    onError: fail,
  })

  const hint = msg?.text ?? (sel ? 'Now tap or drop it on a new day and time.' : 'Drag a post to a new day or time. On a phone: tap a post, then tap the new spot.')
  const days = weekDays(week)

  return (
    <>
      <Guide posts={shown} />
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-line bg-white px-4 py-3">
        <span role="status" className={`text-[15px] font-semibold ${msg?.error ? 'text-red-700' : 'text-brand-ink'}`}>{hint}</span>
        <div className="flex flex-wrap gap-3.5 text-[13px] text-stone-700">
          {legend.map(([label, cls]) => <span key={label} className="flex items-center gap-1.5"><span aria-hidden="true" className={`size-3 rounded border-2 ${cls}`} />{label}</span>)}
        </div>
      </div>
      <div className="overflow-x-auto pb-1.5">
        <div className="grid min-w-[980px] grid-cols-[96px_repeat(7,minmax(118px,1fr))] gap-2">
          <div />
          {days.map((d) => (
            <div key={d} className="flex flex-col items-center gap-0.5 py-1.5">
              <span className="text-sm font-bold">{dayName(d, { weekday: 'short' })}</span>
              <span className="text-xs text-stone-500">{dayName(d, { month: 'short', day: 'numeric' })}</span>
              {d === today && <span className="rounded-full bg-brand-gold px-2 py-px text-[11px] font-bold text-white">Today</span>}
            </div>
          ))}
          {slots.map((s, si) => [
            <div key={s.label} className="flex flex-col justify-center gap-0.5 pr-1">
              <span className="text-sm font-bold">{s.label}</span>
              <span className="text-xs text-stone-500">{timeName(s.hour)}</span>
              <span className="text-[11px] font-semibold text-stone-600">{s.best}</span>
            </div>,
            ...days.map((d) => {
              const key = `${d}-${si}`
              const open = slotOpen(d, si)
              const cell = !open ? 'border border-line bg-[#F3EEE6]' : over === key ? 'border-2 border-brand-gold bg-brand-cream' : sel ? 'cursor-pointer border-2 border-dashed border-brand-gold bg-[#FBF5E9]' : 'border border-line bg-white'
              return (
                <div key={key} aria-label={`${dayName(d, { weekday: 'short', month: 'short', day: 'numeric' })}, ${timeName(s.hour)}`}
                  onClick={() => sel && moveTo(sel.id, d, si)}
                  onDragOver={(e) => { if (!open) return; e.preventDefault(); if (over !== key) setOver(key) }}
                  onDragLeave={() => setOver((o) => (o === key ? null : o))}
                  onDrop={(e) => { e.preventDefault(); moveTo(e.dataTransfer.getData('text/plain') || selected, d, si) }}
                  className={`flex min-h-[132px] flex-col gap-2 rounded-xl p-2 ${cell}`}>
                  {shown.filter((p) => etParts(p.dueAt).date === d && slotOf(p.dueAt) === si).map((p) => (
                    <button key={p.id} type="button" draggable={canMove(p)}
                      aria-label={`${look[p.status].label}, ${dueLabel(p.dueAt)}, ${p.channels.map((c) => channelNames[c] ?? c).join(' and ')}`}
                      onDragStart={(e) => { if (!canMove(p)) { e.preventDefault(); return } e.dataTransfer.setData('text/plain', p.id); setSelected(p.id); setMsg(null) }}
                      onDragEnd={() => setOver(null)}
                      onClick={(e) => { e.stopPropagation(); pick(p) }}
                      className={`flex w-full flex-col gap-1.5 rounded-[10px] border-2 px-[9px] py-2 text-left text-[13px] leading-snug ${look[p.status].chip} ${selected === p.id ? 'shadow-[0_0_0_3px_#0a1f5c]' : ''}`}>
                      <span className="flex w-full items-center justify-between gap-1">
                        <span className={`rounded-full px-[7px] py-0.5 text-[11px] font-bold ${look[p.status].tag}`}>{look[p.status].label}</span>
                        {p.photoId && <span className="text-[11px] text-stone-600">Photo</span>}
                      </span>
                      <span className="flex flex-wrap gap-1">
                        {p.channels.map((c) => <span key={c} className={`rounded-md px-1.5 py-px text-[11px] font-bold ${chColor[c] ?? ''}`}>{short[c] ?? c}</span>)}
                      </span>
                      <span className="line-clamp-3">{p.text}</span>
                    </button>
                  ))}
                </div>
              )
            }),
          ])}
        </div>
      </div>
      {sel && (
        <section aria-label="Selected post" className="flex flex-wrap items-center justify-between gap-3 rounded-[14px] border-2 border-brand-ink bg-white px-4 py-3.5">
          <div className="flex min-w-0 flex-[1_1_320px] flex-col gap-1">
            <span className="text-[13px] text-stone-500">Selected · {dueLabel(sel.dueAt)}</span>
            <span className="line-clamp-3 text-[15px] leading-normal">{sel.text}</span>
          </div>
          <div className="flex flex-wrap gap-2">
            <Link to={`/admin/social/posts/${sel.id}`} className={`${button} flex items-center border border-line bg-white text-brand-gold no-underline`}>Fine-tune with Sky →</Link>
            {sel.status === 'Draft' && <button type="button" disabled={approve.isPending || !sel.photoId} title={sel.photoId ? undefined : 'Add a photo first'} onClick={() => doApprove(sel)} className={`${button} bg-[#1f8a4c] text-white`}>{approve.isPending ? 'Approving…' : sel.photoId ? '✓ Approve' : 'Add a photo first'}</button>}
            <button type="button" onClick={() => { setSelected(null); setMsg(null) }} className={`${button} border border-line bg-white text-stone-900`}>Done</button>
          </div>
        </section>
      )}
      <p className="text-[13px] text-stone-500">These times are a starting guess. After a month, your own results tell us which time works best. Times are Eastern. Moving an approved post updates Buffer by itself. A new spot must be at least 10 minutes away.</p>
    </>
  )
}
