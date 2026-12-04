import { useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { photoUrl, type SocialPost } from '../../api/social'
import { useAddIdea, useApprovePost, useCancelPost, useDeleteIdea, useIdeaToPost, usePlanWeek, useRejectPost, useSocialChannels, useSocialIdeas, useSocialPosted, useSocialWeek, useSuggestIdeas } from '../../hooks/useSocial'
import { errorMessage } from '../../lib/http'
import { Board } from './SocialBoard'
import { channelLabel, channelNames, dueLabel, statsParts, needsOk, parseLinks, rejectReasons, shiftWeek, statusLabel, todayIso, weekLabel, weekStart } from '../../lib/social'

const tabs = [{ id: 'week', label: 'This week' }, { id: 'ideas', label: 'Ideas' }, { id: 'posted', label: 'Posted' }] as const
type TabId = (typeof tabs)[number]['id']
const small = 'min-h-10 rounded-[10px] px-3 text-[13px] font-semibold disabled:opacity-60'
const plain = `${small} border border-line bg-white text-slate-900 hover:border-brand-blue`
const primary = `${small} bg-brand-blue text-white hover:bg-brand-navy`
const card = 'flex flex-col gap-2.5 rounded-[14px] border border-line bg-white p-[18px]'
const badge: Record<SocialPost['status'], string> = {
  Draft: 'bg-[#FFF1D6] text-[#7A4A00]',
  Scheduled: 'bg-[#E1F3E8] text-[#14532D]',
  Rejected: 'bg-[#EEF2F8] text-[#3F4A60]',
  Posted: 'bg-[#E1F3E8] text-[#14532D]',
  Failed: 'bg-[#FBE7EE] text-[#8F1D3F]',
}

export function Accounts() {
  const { data, isPending, isError } = useSocialChannels()
  if (isPending) return <p className="text-sm text-slate-500">Loading accounts…</p>
  if (isError) return <p className="text-sm text-red-600">Could not load the accounts.</p>
  if (!data.configured) return <p className="rounded-lg bg-brand-ice p-3 text-sm text-slate-700"><strong>Connect Buffer</strong> to post. Add the Buffer key in the server settings, then reload this page.</p>
  return (
    <section aria-label="Connected accounts" className="flex flex-wrap gap-2.5">
      {data.channels.map((c) => (
        <div key={c.id} className="flex min-w-[210px] flex-1 items-center gap-3 rounded-[14px] border border-line bg-white p-3">
          {c.avatar ? <img src={c.avatar} alt="" className="size-10 rounded-full" /> : <span className="size-10 rounded-full bg-brand-ice" />}
          <span className="flex min-w-0 flex-col">
            <span className="text-sm font-bold text-brand-navy">{channelNames[c.service] ?? c.service}</span>
            <span className="truncate text-[13px] text-slate-600">{c.displayName || c.name}</span>
          </span>
          <span className={`ml-auto rounded-full px-2.5 py-0.5 text-xs font-bold ${c.disconnected ? 'bg-[#FBE7EE] text-[#8F1D3F]' : 'bg-[#E1F3E8] text-[#14532D]'}`}>
            {c.disconnected ? 'Reconnect in Buffer' : 'Online'}
          </span>
        </div>
      ))}
    </section>
  )
}

function DraftActions({ post }: { post: SocialPost }) {
  const approve = useApprovePost()
  const reject = useRejectPost()
  const [rejecting, setRejecting] = useState(false)
  const busy = approve.isPending || reject.isPending
  const error = approve.error ?? reject.error
  return (
    <>
      <div className="flex flex-wrap gap-2">
        <button type="button" disabled={busy} onClick={() => approve.mutate(post.id)} className={primary}>{approve.isPending ? 'Scheduling…' : 'Approve'}</button>
        <button type="button" disabled={busy} onClick={() => setRejecting(!rejecting)} className={plain}>Reject</button>
        <Link to={`/admin/social/posts/${post.id}`} className={`${plain} flex items-center no-underline`}>Fine-tune with Ella →</Link>
      </div>
      {rejecting && (
        <div className="flex flex-wrap items-center gap-2" aria-label="Why reject">
          <span className="text-sm text-slate-600">Why?</span>
          {rejectReasons.map((reason) => (
            <button key={reason} type="button" disabled={busy} onClick={() => reject.mutate({ id: post.id, reason }, { onSuccess: () => setRejecting(false) })} className={plain}>{reason}</button>
          ))}
          {reject.isPending && <span className="text-sm text-slate-600">Ella is writing a new one…</span>}
        </div>
      )}
      {approve.data && approve.data.skipped.length > 0 && <p role="status" className="text-sm text-slate-700">{approve.data.skipped.join(' ')}</p>}
      {error && <p role="alert" className="text-sm text-red-700">{errorMessage(error)}</p>}
    </>
  )
}

function PostCard({ post }: { post: SocialPost }) {
  const cancel = useCancelPost()
  return (
    <article className={card}>
      <header className="flex flex-wrap items-center gap-2">
        <span className="text-[15px] font-bold text-brand-navy">{dueLabel(post.dueAt)}</span>
        <span className="text-[13px] text-slate-600">{channelLabel(post.channels)}</span>
        <span className={`ml-auto rounded-full px-2.5 py-0.5 text-xs font-bold ${badge[post.status]}`}>{statusLabel(post.status)}</span>
      </header>
      <div className="flex flex-wrap gap-3.5">
        {post.photoId && <img src={photoUrl(post.photoId)} alt="" className="size-24 rounded-lg object-cover" />}
        <p className="min-w-[240px] flex-1 text-[15px] whitespace-pre-wrap text-slate-900">{post.text}</p>
      </div>
      {post.photoIdea && <p className="text-[13px] text-slate-600"><strong>Photo idea:</strong> {post.photoIdea}</p>}
      {post.status === 'Draft' && <DraftActions post={post} />}
      {post.status === 'Scheduled' && (
        <div className="flex flex-wrap items-center gap-2">
          <button type="button" disabled={cancel.isPending} onClick={() => cancel.mutate(post.id)} className={plain}>{cancel.isPending ? 'Cancelling…' : 'Cancel'}</button>
          {cancel.isError && <span role="alert" className="text-sm text-red-700">{errorMessage(cancel.error)}</span>}
        </div>
      )}
      {post.status === 'Rejected' && post.rejectReason && <p className="text-[13px] text-slate-600">Rejected: {post.rejectReason}</p>}
    </article>
  )
}

type View = 'board' | 'list'
const readView = (): View => { try { return localStorage.getItem('social-view') === 'list' ? 'list' : 'board' } catch { return 'board' } }

function Week() {
  const [view, setView] = useState<View>(readView)
  const pickView = (v: View) => { setView(v); try { localStorage.setItem('social-view', v) } catch { return } }
  const [params, setParams] = useSearchParams()
  const week = weekStart(params.get('week') ?? todayIso())
  const { data, isPending, isError } = useSocialWeek(week)
  const plan = usePlanWeek()
  const go = (weeks: number) => setParams((p) => { p.set('week', shiftWeek(week, weeks)); return p }, { replace: true })
  const waiting = data ? needsOk(data) : 0
  return (
    <>
      <div className="flex flex-wrap items-center gap-2.5">
        <button type="button" aria-label="Previous week" onClick={() => go(-1)} className={plain}>‹</button>
        <strong className="min-w-[130px] text-center text-base text-brand-navy">{weekLabel(week)}</strong>
        <button type="button" aria-label="Next week" onClick={() => go(1)} className={plain}>›</button>
        {waiting > 0 && <span className="rounded-full bg-[#FFF1D6] px-2.5 py-0.5 text-xs font-bold text-[#7A4A00]">{waiting} need{waiting === 1 ? 's' : ''} your OK</span>}
        <div role="group" aria-label="View" className="ml-auto flex overflow-hidden rounded-[10px] border border-line bg-white">
          {(['board', 'list'] as const).map((v) => (
            <button key={v} type="button" aria-pressed={view === v} onClick={() => pickView(v)}
              className={`min-h-10 px-4 text-sm capitalize ${view === v ? 'bg-brand-navy font-bold text-white' : 'font-semibold text-slate-900'}`}>{v}</button>
          ))}
        </div>
        <button type="button" disabled={plan.isPending} onClick={() => plan.mutate(week)} className={primary}>{plan.isPending ? 'Ella is writing…' : 'Ella: plan this week'}</button>
      </div>
      {plan.isError && <p role="alert" className="text-sm text-red-700">{errorMessage(plan.error)}</p>}
      {isPending && <p className="text-slate-500">Loading…</p>}
      {isError && <p className="text-red-600">Could not load the posts.</p>}
      {data && data.length === 0 && <p className="rounded-[14px] border border-line bg-white p-6 font-semibold text-slate-600">No posts this week yet. Press “Ella: plan this week”.</p>}
      {data && (view === 'board' ? <Board week={week} posts={data} /> : data.map((p) => <PostCard key={p.id} post={p} />))}
    </>
  )
}

function Ideas() {
  const { data, isPending, isError } = useSocialIdeas()
  const add = useAddIdea()
  const suggest = useSuggestIdeas()
  const remove = useDeleteIdea()
  const make = useIdeaToPost()
  const [text, setText] = useState('')
  const error = add.error ?? suggest.error ?? remove.error ?? make.error
  return (
    <>
      <form className="flex flex-wrap gap-2.5" onSubmit={(e) => { e.preventDefault(); add.mutate(text.trim(), { onSuccess: () => setText('') }) }}>
        <label className="flex min-w-[220px] flex-[1_1_320px]">
          <span className="sr-only">Save an idea</span>
          <input value={text} onChange={(e) => setText(e.target.value)} maxLength={500} placeholder="Save an idea for a post" className="min-h-11 w-full rounded-[10px] border border-line bg-white px-3 text-sm text-slate-900" />
        </label>
        <button type="submit" disabled={!text.trim() || add.isPending} className={`${primary} min-h-11`}>Save idea</button>
        <button type="button" disabled={suggest.isPending} onClick={() => suggest.mutate()} className={`${plain} min-h-11`}>{suggest.isPending ? 'Ella is thinking…' : 'Ella: suggest 3 ideas'}</button>
      </form>
      {error && <p role="alert" className="text-sm text-red-700">{errorMessage(error)}</p>}
      {isPending && <p className="text-slate-500">Loading…</p>}
      {isError && <p className="text-red-600">Could not load the ideas.</p>}
      {data && data.length === 0 && <p className="rounded-[14px] border border-line bg-white p-6 font-semibold text-slate-600">No ideas saved yet.</p>}
      {data && data.length > 0 && (
        <section aria-label="Ideas" className="flex flex-col rounded-[14px] border border-line bg-white">
          {data.map((i) => (
            <div key={i.id} className="flex flex-wrap items-center gap-3 border-b border-[#E3E9F3] px-[18px] py-3.5 last:border-b-0">
              <span className="min-w-[220px] flex-1 text-[15px] text-slate-900">{i.text}{i.fromElla && <span className="ml-2 rounded-full bg-brand-ice px-2 py-0.5 text-xs font-bold text-brand-blue">Ella's idea</span>}</span>
              <button type="button" disabled={make.isPending} onClick={() => make.mutate(i.id)} className={primary}>{make.isPending && make.variables === i.id ? 'Ella is writing…' : 'Turn into a post →'}</button>
              <button type="button" disabled={remove.isPending} onClick={() => remove.mutate(i.id)} className={plain}>Delete</button>
            </div>
          ))}
        </section>
      )}
      {make.isSuccess && <p role="status" className="text-sm text-slate-700">Done. The new draft is in “This week”.</p>}
    </>
  )
}

function Posted() {
  const { data, isPending, isError } = useSocialPosted()
  if (isPending) return <p className="text-slate-500">Loading…</p>
  if (isError) return <p className="text-red-600">Could not load the posted list.</p>
  if (data.posts.length === 0) return <p className="rounded-[14px] border border-line bg-white p-6 font-semibold text-slate-600">Nothing has been posted yet.</p>
  return (
    <section aria-label="Posted" className="flex flex-col rounded-[14px] border border-line bg-white">
      {data.posts.map((p) => (
        <div key={p.id} className="flex flex-wrap items-center gap-3 border-b border-[#E3E9F3] px-[18px] py-3.5 last:border-b-0">
          <span className="flex min-w-[220px] flex-1 flex-col">
            <span className="text-sm font-bold text-brand-navy">{dueLabel(p.dueAt)} · <span className="font-normal text-slate-600">{channelLabel(p.channels)}</span></span>
            <span className="line-clamp-2 text-[15px] text-slate-900">{p.text}</span>
            {p.status === 'Failed' && p.error && <span className="text-[13px] text-red-700">{p.error}</span>}
            {p.status === 'Posted' && (p.stats ? (
              <span className="mt-1 flex flex-wrap gap-x-3 text-[13px] text-slate-600" title="Buffer updates these numbers once a day.">
                {statsParts(p.stats).map((s) => <span key={s.label}><b className="text-slate-900">{s.value}</b> {s.label}</span>)}
              </span>
            ) : <span className="mt-1 text-[13px] text-slate-500">Numbers show up within a day.</span>)}
          </span>
          {p.id === data.bestId && <span className="rounded-full bg-[#fff4d6] px-2.5 py-0.5 text-xs font-bold text-[#7a5a00]">Best in 30 days</span>}
          <span className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${badge[p.status]}`}>{statusLabel(p.status)}</span>
          {parseLinks(p.links).map((l) => (
            <a key={l.service} href={l.url} target="_blank" rel="noreferrer" className={`${plain} flex items-center no-underline`}>View post ↗ <span className="ml-1 text-slate-600">{channelNames[l.service] ?? l.service}</span></a>
          ))}
        </div>
      ))}
    </section>
  )
}

export function SocialPage() {
  const [params, setParams] = useSearchParams()
  const tab: TabId = tabs.find((t) => t.id === params.get('tab'))?.id ?? 'week'
  const pick = (id: TabId) => setParams(id === 'week' ? {} : { tab: id })
  return (
    <div className="flex flex-col gap-5">
      <header className="flex flex-col gap-1.5">
        <span className="text-xs font-semibold tracking-wider text-brand-blue uppercase">Ella writes · you approve · Buffer posts</span>
        <h1 className="text-3xl font-bold text-brand-navy">Social posts</h1>
        <p className="max-w-[720px] text-base text-slate-600">Nothing is posted until you press Approve.</p>
      </header>
      <Accounts />
      <div role="tablist" aria-label="Social tabs" className="flex flex-wrap gap-2">
        {tabs.map((t) => (
          <button key={t.id} type="button" role="tab" aria-selected={t.id === tab} onClick={() => pick(t.id)}
            className={`min-h-10 rounded-full px-4 text-sm font-bold ${t.id === tab ? 'bg-brand-navy text-white' : 'border border-line bg-white text-slate-900 hover:border-brand-blue'}`}>{t.label}</button>
        ))}
      </div>
      {tab === 'week' && <Week />}
      {tab === 'ideas' && <Ideas />}
      {tab === 'posted' && <Posted />}
    </div>
  )
}
