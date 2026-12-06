import { useState, type ChangeEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import { photoUrl, type PhotoConsent, type SocialPost, type SocialPostDetail } from '../../api/social'
import { PostMaker } from '../../components/PostMaker'
import { ReadyPostGrid } from '../../components/ReadyPosts'
import { useLoaded } from '../../hooks/useDesignImages'
import { useApprovePost, useCancelPost, useRevisePost, useSaveVersion, useSchedulePost, useSocialPost, useUndoVersion, useUploadPhoto } from '../../hooks/useSocial'
import { errorMessage } from '../../lib/http'
import type { ReadyPost } from '../../lib/postDesigns'
import { allChannels, approvedNote, askedSky, channelNames, consentLabels, etParts, etToIso, lengthNote, quickAsks, resizePhoto, statusLabel, stepIndex, textLimits, versionBy, versionLine } from '../../lib/social'
import { Accounts } from './SocialPage'

const steps = ['Idea', "Sky's draft", 'Fine-tune', 'Approve & schedule', 'Posted']
const panel = 'flex min-w-0 flex-col gap-3 rounded-2xl border border-line bg-white p-[18px]'
const field = 'min-h-11 rounded-[10px] border border-line bg-white px-3 text-[15px] text-stone-900'
const primary = 'min-h-11 rounded-[10px] bg-brand-gold px-4 text-[15px] font-semibold text-white hover:bg-brand-ink disabled:opacity-60'
const plain = 'min-h-11 rounded-[10px] border border-line bg-white px-4 text-[15px] font-semibold text-stone-900 hover:border-brand-gold disabled:opacity-60'
const chip = 'min-h-9 rounded-full border border-line bg-white px-3 text-[13px] font-semibold hover:border-brand-gold disabled:opacity-60'

function Stepper({ at }: { at: number }) {
  return (
    <ol aria-label="Progress" className="flex flex-wrap items-center gap-2.5 rounded-2xl border border-line bg-white px-5 py-4">
      {steps.map((name, i) => {
        const n = i + 1
        const done = n < at || at === 5
        const now = n === at && at !== 5
        return (
          <li key={name} className="flex flex-[1_1_auto] items-center gap-2" aria-current={now ? 'step' : undefined}>
            <span className={`flex size-[30px] flex-none items-center justify-center rounded-full font-bold ${done ? 'bg-[#1f8a4c] text-white' : now ? 'bg-brand-gold text-white ring-4 ring-brand-cream' : 'border-2 border-stone-300 text-stone-500'}`}>{done ? '✓' : n}</span>
            <span className={`text-sm font-semibold ${done ? 'text-[#0f5132]' : now ? 'font-bold text-brand-ink' : 'text-stone-500'}`}>{name}</span>
            {n < steps.length && <span aria-hidden="true" className="h-0.5 min-w-4 flex-1 bg-stone-300" />}
          </li>
        )
      })}
    </ol>
  )
}

function FactCheck({ detail }: { detail: SocialPostDetail }) {
  return (
    <div className="flex flex-col gap-2 border-t border-line pt-3">
      <span className="text-sm font-bold text-brand-ink">Fact check</span>
      {lengthNote(detail.post.channels, detail.post.text) && <div className="flex gap-2.5 text-sm"><span className="font-bold text-stone-600">Tip</span><span>{lengthNote(detail.post.channels, detail.post.text)}</span></div>}
      {detail.check.map((c) => (
        <div key={c.text} className="flex gap-2.5 text-sm">
          <span className={`font-bold ${c.kind === 'OK' ? 'text-[#0f5132]' : 'text-[#8F1D3F]'}`}>{c.kind}</span>
          <span>{c.text}</span>
        </div>
      ))}
    </div>
  )
}

function AskSky({ detail }: { detail: SocialPostDetail }) {
  const revise = useRevisePost()
  const [ask, setAsk] = useState('')
  const send = (instruction: string) => revise.mutate({ id: detail.post.id, instruction }, { onSuccess: () => setAsk('') })
  return (
    <>
      <div className="flex max-h-[360px] flex-col gap-2.5 overflow-auto rounded-xl bg-stone-50 p-3">
        {[...detail.versions].reverse().map((v) => (
          <div key={v.number} className="flex flex-col gap-2.5">
            {askedSky(v) && <div className="max-w-[85%] self-end rounded-[14px_14px_4px_14px] bg-brand-gold px-3.5 py-2.5 text-sm text-white">{v.instruction}</div>}
            <div className="flex max-w-[90%] flex-col gap-1 self-start">
              <span className="text-xs font-bold text-brand-ink">{versionBy(v)}</span>
              <div className="rounded-[14px_14px_14px_4px] bg-brand-cream px-3.5 py-2.5 text-sm text-stone-900">{versionLine(v)}</div>
            </div>
          </div>
        ))}
        {revise.isPending && <p className="text-sm text-stone-600">Sky is rewriting…</p>}
      </div>
      <div className="flex flex-wrap gap-1.5">
        {quickAsks.map((q) => <button key={q} type="button" disabled={revise.isPending} onClick={() => send(q)} className={chip}>{q}</button>)}
      </div>
      <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); if (ask.trim()) send(ask.trim()) }}>
        <label className="flex min-w-0 flex-1">
          <span className="sr-only">Tell Sky what to change</span>
          <input value={ask} onChange={(e) => setAsk(e.target.value)} maxLength={300} placeholder="Tell Sky what to change…" className={`${field} w-full`} />
        </label>
        <button type="submit" disabled={!ask.trim() || revise.isPending} className={primary}>Send</button>
      </form>
      {revise.isError && <p role="alert" className="text-sm text-red-700">{errorMessage(revise.error)}</p>}
    </>
  )
}

function EditMyself({ post }: { post: SocialPost }) {
  const save = useSaveVersion()
  const [text, setText] = useState(post.text)
  const discard = () => setText(post.text)
  const onSave = () => save.mutate({ id: post.id, text: text.trim() })
  const box = 'w-full rounded-[10px] border-2 border-brand-gold p-3 text-[15px] leading-normal'
  return (
    <>
      <label className="flex flex-col gap-1.5">
        <span className="flex justify-between text-[13px] font-semibold text-stone-600"><span>Your text · {post.channels.map((c) => channelNames[c] ?? c).join(' + ')}</span><span className="tabular-nums">{text.length.toLocaleString()} / {textLimits.text.toLocaleString()}</span></span>
        <textarea rows={9} value={text} maxLength={textLimits.text} onChange={(e) => setText(e.target.value)} className={box} />
      </label>
      {lengthNote(post.channels, text) && <span className="text-[13px] text-stone-600">{lengthNote(post.channels, text)}</span>}
      <div className="flex flex-wrap gap-2">
        <button type="button" onClick={onSave} disabled={!text.trim() || save.isPending} className={primary}>{save.isPending ? 'Saving…' : 'Save my version'}</button>
        <button type="button" onClick={discard} className={plain}>Discard changes</button>
      </div>
      <span className="text-[13px] text-stone-600">Your words are kept exactly as you write them. Sky only runs the fact check, and you can switch back to Ask Sky anytime.</span>
      {save.isSuccess && <p role="status" className="text-sm text-green-700">Saved as version {save.data.version}.</p>}
      {save.isError && <p role="alert" className="text-sm text-red-700">{errorMessage(save.error)}</p>}
    </>
  )
}

function MakePicture({ busy, onUse }: { busy: boolean; onUse: (photo: Blob) => void }) {
  const loaded = useLoaded()
  const [start, setStart] = useState<{ post?: ReadyPost; n: number }>({ n: 0 })
  const pick = (post?: ReadyPost) => setStart((s) => ({ post, n: s.n + 1 }))
  return (
    <div className="flex flex-col gap-3 rounded-xl border border-line p-3">
      <div className="flex flex-wrap items-center gap-2">
        <span className="mr-auto text-[13px] font-semibold text-stone-700">Start from a ready post</span>
        <button type="button" onClick={() => pick()} className={`${chip} rounded-lg`}>Start blank</button>
      </div>
      <div className="max-h-[360px] overflow-auto pr-1"><ReadyPostGrid small loaded={loaded} picked={start.post?.name} onOpen={pick} /></div>
      <span className="text-xs text-stone-600">Or pick a design below and use your own photo or one of your Sunstone photos.</span>
      <PostMaker key={start.n} start={start.post} busy={busy} useLabel="Use on this post" onUse={onUse} />
    </div>
  )
}

function Preview({ post, consent }: { post: SocialPost; consent: PhotoConsent | null }) {
  const [picked, setPicked] = useState(post.channels[0] ?? 'instagram')
  const channel = post.channels.includes(picked) ? picked : post.channels[0] ?? 'instagram'
  const undo = useUndoVersion()
  const upload = useUploadPhoto()
  const [photoError, setPhotoError] = useState('')
  const [kind, setKind] = useState<PhotoConsent | null>(null)
  const [making, setMaking] = useState(false)
  const draft = post.status === 'Draft'
  const text = post.text

  const onMade = (photo: Blob) => {
    if (!kind) { setPhotoError('Choose what\'s in the photo first.'); return }
    setPhotoError('')
    upload.mutate({ id: post.id, photo, consent: kind }, { onSuccess: () => { setKind(null); setMaking(false) } })
  }

  const onPhoto = async (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0]
    e.target.value = ''
    if (!file || !kind) return
    setPhotoError('')
    try { upload.mutate({ id: post.id, photo: await resizePhoto(file), consent: kind }, { onSuccess: () => setKind(null) }) } catch { setPhotoError('Could not read that photo. Try a JPEG or PNG.') }
  }

  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-2.5">
        <div className="flex gap-1.5" role="tablist" aria-label="Preview channel">
          {post.channels.map((c) => (
            <button key={c} type="button" role="tab" aria-selected={c === channel} onClick={() => setPicked(c)}
              className={`min-h-9 rounded-full px-3.5 text-[13px] font-semibold ${c === channel ? 'bg-brand-ink text-white' : 'border border-line bg-white text-stone-900'}`}>{channelNames[c] ?? c}</button>
          ))}
        </div>
        <span className="text-[13px] text-stone-600">
          Version {post.version} of {post.version}{post.byOwner ? ' · yours' : ''}
          {draft && post.version > 1 && <> · <button type="button" disabled={undo.isPending} onClick={() => undo.mutate(post.id)} className="font-semibold text-brand-gold underline">Undo</button></>}
        </span>
      </div>
      {undo.isError && <p role="alert" className="text-sm text-red-700">{errorMessage(undo.error)}</p>}
      <article className="overflow-hidden rounded-2xl border border-line bg-white">
        <div className="px-3.5 py-3 text-sm font-bold">{channelNames[channel] ?? channel}</div>
        {post.photoId
          ? <img src={photoUrl(post.photoId)} alt={post.photoIdea || 'Post photo'} className="max-h-[300px] w-full object-cover" />
          : <div className="flex aspect-square max-h-[300px] w-full items-end justify-center bg-stone-100 p-2.5"><span className="rounded-md bg-white/90 px-2 py-1 text-xs font-semibold">Photo idea: {post.photoIdea || 'none yet'}</span></div>}
        <p className="m-0 px-3.5 py-3 text-sm leading-relaxed whitespace-pre-wrap">{text}</p>
        {draft && (
          <div className="flex flex-col gap-2 px-3.5 pb-3.5">
            {post.photoId && <span className="text-xs text-stone-600">Photo: {consent ? consentLabels[consent] : 'not marked yet. Upload it again and choose what it shows.'}</span>}
            <fieldset className="flex flex-col gap-1.5">
              <legend className="mb-1 text-[13px] font-semibold text-stone-700">What's in the photo? (required)</legend>
              {(Object.keys(consentLabels) as PhotoConsent[]).map((k) => (
                <label key={k} className="flex min-h-9 items-center gap-2 text-sm">
                  <input type="radio" name={`consent-${post.id}`} checked={kind === k} onChange={() => setKind(k)} />{consentLabels[k]}
                </label>
              ))}
            </fieldset>
            <div className="flex flex-wrap gap-2">
              <label className={`${chip} flex w-fit items-center rounded-lg ${kind ? 'cursor-pointer' : 'cursor-not-allowed opacity-60'}`}>
                {upload.isPending ? 'Uploading…' : post.photoId ? 'Change photo' : 'Add photo'}
                <input type="file" accept="image/jpeg,image/png,image/webp" onChange={onPhoto} disabled={upload.isPending || !kind} className="sr-only" />
              </label>
              <button type="button" aria-expanded={making} onClick={() => setMaking(!making)} className={`${chip} rounded-lg`}>{making ? 'Close picture maker' : 'Make a picture with text'}</button>
            </div>
            {!kind && <span className="text-xs text-stone-600">Choose what's in the photo first. A client photo needs their OK.</span>}
            {!post.photoId && <span className="text-xs text-stone-600">Every post needs a photo before you approve it.</span>}
            {making && <MakePicture busy={upload.isPending} onUse={onMade} />}
            {(photoError || upload.isError) && <span role="alert" className="text-sm text-red-700">{photoError || errorMessage(upload.error)}</span>}
          </div>
        )}
      </article>
    </>
  )
}

function Schedule({ detail, approve }: { detail: SocialPostDetail; approve: ReturnType<typeof useApprovePost> }) {
  const { post } = detail
  const start = etParts(post.dueAt)
  const [date, setDate] = useState(start.date)
  const [time, setTime] = useState(start.time)
  const [channels, setChannels] = useState(post.channels)
  const schedule = useSchedulePost()
  const blocked = detail.check.some((c) => c.kind !== 'OK')
  const noPhoto = !post.photoId
  const changed = date !== start.date || time !== start.time || channels.join() !== post.channels.join()
  const busy = schedule.isPending || approve.isPending
  const toggle = (c: string) => setChannels(allChannels.filter((x) => (x === c ? !channels.includes(c) : channels.includes(x))))

  const onApprove = async () => {
    if (changed) await schedule.mutateAsync({ id: post.id, dueAt: etToIso(date, time), channels })
    approve.mutate(post.id)
  }

  return (
    <section aria-label="Schedule" className={panel}>
      <div className="flex flex-wrap gap-2.5">
        <label className="flex flex-[1_1_150px] flex-col gap-1 text-[13px] font-semibold text-stone-600">Day
          <input type="date" value={date} onChange={(e) => setDate(e.target.value)} className={field} />
        </label>
        <label className="flex flex-[1_1_110px] flex-col gap-1 text-[13px] font-semibold text-stone-600">Time (Eastern)
          <input type="time" value={time} onChange={(e) => setTime(e.target.value)} className={field} />
        </label>
      </div>
      <div className="flex flex-wrap gap-3.5 text-sm">
        {allChannels.map((c) => <label key={c} className="flex items-center gap-1.5"><input type="checkbox" checked={channels.includes(c)} onChange={() => toggle(c)} />{channelNames[c]}</label>)}
      </div>
      <button type="button" disabled={blocked || noPhoto || busy || channels.length === 0 || !date || !time} onClick={() => { onApprove().catch(() => undefined) }}
        className="min-h-11 rounded-[10px] bg-[#1f8a4c] px-4 text-[15px] font-semibold text-white hover:bg-[#166b3a] disabled:opacity-60">
        {busy ? 'Approving…' : '✓ Approve'}
      </button>
      <span className="text-xs text-stone-600">{blocked ? 'Fix the fact check lines first.' : noPhoto ? 'Add a photo first.' : 'The app sends it to Buffer for this time, a few at a time so you stay on the free plan. You can cancel until it posts.'}</span>
      {(schedule.isError || approve.isError) && <p role="alert" className="text-sm text-red-700">{errorMessage(schedule.error ?? approve.error)}</p>}
    </section>
  )
}

function Locked({ post }: { post: SocialPost }) {
  const cancel = useCancelPost()
  const canCancel = post.status === 'Approved' || post.status === 'Scheduled'
  return (
    <div className="flex flex-col gap-2">
      <p className="text-[15px] font-semibold text-stone-700">This post is {statusLabel(post.status).toLowerCase()}. {canCancel ? 'To change it, cancel it first. It goes back to a draft.' : 'Only a draft can be changed.'}</p>
      {canCancel && <p className="text-sm text-stone-600">{approvedNote(post)}</p>}
      {canCancel && <button type="button" disabled={cancel.isPending} onClick={() => cancel.mutate(post.id)} className={`${plain} w-fit`}>{cancel.isPending ? 'Cancelling…' : 'Cancel and edit'}</button>}
      {post.status === 'Draft' && post.error && <p role="alert" className="text-sm text-red-700">{post.error}</p>}
      {cancel.isError && <p role="alert" className="text-sm text-red-700">{errorMessage(cancel.error)}</p>}
    </div>
  )
}

export function SocialPostPage() {
  const { id = '' } = useParams()
  const { data, isPending, isError } = useSocialPost(id)
  const [mode, setMode] = useState<'sky' | 'own'>('sky')
  const approve = useApprovePost()

  return (
    <div className="flex flex-col gap-5">
      <header className="flex flex-col gap-1.5">
        <span className="text-xs font-semibold tracking-wider text-brand-gold uppercase">Sky writes · you approve · Buffer posts</span>
        <h1 className="text-3xl font-bold text-brand-ink">Social posts</h1>
      </header>
      <Accounts />
      <Link to="/admin/social" className="w-fit text-sm font-semibold text-brand-gold no-underline hover:underline">‹ Back to this week</Link>
      {isPending && <p className="text-stone-500">Loading…</p>}
      {isError && <p className="text-red-600">Could not load this post.</p>}
      {data && (
        <>
          <Stepper at={stepIndex(data.post.status)} />
          <div className="flex flex-wrap items-start gap-5">
            <section aria-label="Work with Sky" className={`${panel} flex-[1_1_360px]`}>
              {data.post.status === 'Draft' ? (
                <>
                  {data.post.error && <p role="alert" className="rounded-lg bg-[#FBE7EE] p-3 text-sm text-[#8F1D3F]">{data.post.error}</p>}
                  <div role="tablist" aria-label="How to edit" className="flex gap-1 rounded-xl bg-brand-cream p-1">
                    {([['sky', '✨ Ask Sky'], ['own', '✎ Edit myself']] as const).map(([m, label]) => (
                      <button key={m} type="button" role="tab" aria-selected={mode === m} onClick={() => setMode(m)}
                        className={`min-h-10 flex-1 rounded-[9px] text-sm font-bold ${mode === m ? 'bg-brand-ink text-white' : 'text-stone-700'}`}>{label}</button>
                    ))}
                  </div>
                  {mode === 'sky' ? <AskSky detail={data} /> : <EditMyself key={data.post.version} post={data.post} />}
                </>
              ) : (
                <Locked post={data.post} />
              )}
              <FactCheck detail={data} />
            </section>
            <section aria-label="Preview" className="flex min-w-0 flex-[1_1_340px] flex-col gap-3">
              <Preview post={data.post} consent={data.photoConsent} />
              {data.post.status === 'Draft' && <Schedule key={`${data.post.dueAt}${data.post.channels.join()}`} detail={data} approve={approve} />}
              {approve.isSuccess && <p role="status" className="rounded-lg bg-[#E1F3E8] p-3 text-sm text-[#14532D]">{approvedNote(approve.data)}</p>}
            </section>
          </div>
        </>
      )}
    </div>
  )
}
