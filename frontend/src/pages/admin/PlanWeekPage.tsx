import { useEffect, useMemo, useRef, useState, type ChangeEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { libraryImageUrl, photoUrl, type LibraryPhoto, type PhotoConsent, type SocialPicture, type SocialPost } from '../../api/social'
import { ReadyPostGrid } from '../../components/ReadyPosts'
import { imagesFor, useLibraryImages, useLoaded, type Loaded } from '../../hooks/useDesignImages'
import { useAddLibraryPhoto, useApprovePost, useApproveWeek, useFillPictures, useLibrary, usePlanWeek, useSaveVersion, useSchedulePost, useSocialWeek, useUploadPhoto } from '../../hooks/useSocial'
import { errorMessage } from '../../lib/http'
import { shrinkPhoto } from '../../lib/pictures'
import { consentFor, dayLabel, dayShort, defaultWeek, livePosts, needsCard, needsPicture, ownPhotoState, pictureState, renderPicture, storyCount, storyLine, swapPhoto, timeLabel, timeReason, weekReady, workWeekLabel } from '../../lib/planWeek'
import { designSize, drawDesign, photoPath, sunstonePhotos, type DesignState, type ReadyPost } from '../../lib/postDesigns'
import { channelColour, channelNames, consentLabels, etParts, etToIso, shiftWeek, statusLabel, textLimits, todayIso, weekResult } from '../../lib/social'

const small = 'min-h-10 rounded-[10px] px-3.5 text-sm font-semibold disabled:opacity-60'
const plain = `${small} border border-line bg-white text-stone-900 hover:border-brand-gold`
const primary = `${small} bg-brand-gold text-white hover:bg-brand-ink`
const green = 'min-h-11 rounded-[10px] bg-[#1f7a45] px-4 text-[15px] font-semibold text-white hover:bg-[#166b3a] disabled:opacity-60'
const scale = 176 / designSize.width

type Picked = { state: DesignState; photo: string | null; own?: ImageBitmap }

const fromPicture = (picture: SocialPicture): Picked => ({ state: pictureState(picture), photo: picture.photo })

async function attach(picked: Picked, loaded: Loaded) {
  return renderPicture(picked.state, { photo: picked.own ?? (picked.photo ? loaded.photos[picked.photo] ?? null : null), logo: loaded.logo })
}

function Drawn({ picked, loaded }: { picked: Picked; loaded: Loaded | null }) {
  const canvas = useRef<HTMLCanvasElement>(null)
  useEffect(() => {
    const ctx = canvas.current?.getContext('2d')
    if (!ctx || !loaded) return
    ctx.setTransform(scale, 0, 0, scale, 0, 0)
    drawDesign(ctx, picked.state, picked.own ? { photo: picked.own, logo: loaded.logo } : imagesFor({ name: '', photo: picked.photo, state: picked.state }, loaded))
  }, [picked, loaded])
  return <canvas ref={canvas} width={designSize.width * scale} height={designSize.height * scale} aria-hidden="true" className="aspect-[4/5] w-[176px] rounded-[10px] bg-stone-100" />
}

function Swap({ post, loaded, library, onPick, busy }: { post: SocialPost; loaded: Loaded | null; library: LibraryPhoto[]; onPick: (picked: Picked, consent?: PhotoConsent) => void; busy: boolean }) {
  const ready = (r: ReadyPost) => onPick({ state: r.state, photo: r.photo })
  const photo = (name: string, consent?: PhotoConsent) => onPick(fromPicture(swapPhoto(post.picture, name)), consent)
  return (
    <section aria-label="Swap picture" className="flex w-full flex-col gap-3 rounded-xl border-2 border-brand-gold bg-white p-3">
      {library.length > 0 && (
        <>
          <strong className="text-sm text-brand-ink">My photos</strong>
          <div className="flex flex-wrap gap-2">
            {library.map((p) => (
              <button key={p.id} type="button" disabled={busy} onClick={() => photo(p.name, p.consent)} aria-label={`Use my photo ${p.note || 'with no note'}`} title={p.note}
                className="overflow-hidden rounded-lg border border-line hover:border-brand-gold disabled:opacity-60">
                <img src={libraryImageUrl(p.id)} alt="" className="size-16 object-cover" />
              </button>
            ))}
          </div>
        </>
      )}
      <strong className="text-sm text-brand-ink">{post.picture ? 'Same words, another Sunstone photo' : 'Use a Sunstone photo'}</strong>
      <div className="flex flex-wrap gap-2">
        {sunstonePhotos.map((name) => (
          <button key={name} type="button" disabled={busy} onClick={() => photo(name)} aria-label={`Use the ${name.replace(/-/g, ' ')} photo`}
            className="overflow-hidden rounded-lg border border-line hover:border-brand-gold disabled:opacity-60">
            <img src={photoPath(name)} alt="" className="size-16 object-cover" />
          </button>
        ))}
      </div>
      <strong className="text-sm text-brand-ink">Or one of your ready posts</strong>
      <ReadyPostGrid loaded={loaded} small onOpen={ready} />
    </section>
  )
}

function DayCard({ post, loaded, library }: { post: SocialPost; loaded: Loaded | null; library: LibraryPhoto[] }) {
  const upload = useUploadPhoto()
  const keep = useAddLibraryPhoto()
  const save = useSaveVersion()
  const schedule = useSchedulePost()
  const approve = useApprovePost()
  const [swapping, setSwapping] = useState(false)
  const [editing, setEditing] = useState(false)
  const [text, setText] = useState(post.text)
  const [moving, setMoving] = useState(false)
  const [when, setWhen] = useState(etParts(post.dueAt))
  const [preview, setPreview] = useState<Picked | null>(null)
  const [renderError, setRenderError] = useState('')
  const [mine, setMine] = useState<Picked | null>(null)
  const [kind, setKind] = useState<PhotoConsent | null>(null)
  const [note, setNote] = useState('')
  const [keepIt, setKeepIt] = useState(true)
  const tried = useRef(false)
  const draft = post.status === 'Draft'

  const put = async (picked: Picked, consent: PhotoConsent = 'Product') => {
    if (!loaded) return
    setPreview(picked)
    setRenderError('')
    try {
      const photo = await attach(picked, loaded)
      upload.mutate({ id: post.id, photo, consent }, { onSuccess: () => { setSwapping(false); setPreview(null); setMine(null); setKind(null) } })
    } catch (err) {
      setRenderError(err instanceof Error ? err.message : 'Could not make the picture.')
    }
  }

  const onMine = async (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0]
    e.target.value = ''
    if (!file) return
    setRenderError('')
    try {
      setMine({ state: ownPhotoState(post.picture), photo: null, own: await createImageBitmap(file, { imageOrientation: 'from-image' }) })
      setKind(null)
      setNote('')
      setKeepIt(true)
      setSwapping(false)
    } catch {
      setRenderError('Could not open that photo. Try a JPEG or PNG.')
    }
  }

  useEffect(() => {
    if (!loaded || tried.current || !needsPicture(post) || !post.picture) return
    tried.current = true
    void put(fromPicture(post.picture), consentFor(post.picture.photo, library))
  })

  const attachMine = async (picked: Picked, consent: PhotoConsent) => {
    if (keepIt && picked.own) {
      try {
        await keep.mutateAsync({ photo: await shrinkPhoto(picked.own), consent, note: note.trim() })
      } catch {
        return
      }
    }
    await put(picked, consent)
  }

  const shown = preview ?? mine ?? (!post.photoId && post.picture ? fromPicture(post.picture) : null)
  const error = upload.error ?? keep.error ?? save.error ?? schedule.error ?? approve.error

  return (
    <article aria-label={dayLabel(post.dueAt)} className="flex flex-wrap gap-5 rounded-2xl border border-line bg-white p-[18px]">
      <div className="flex w-[176px] flex-none flex-col gap-2">
        <span className="text-[13px] font-bold tracking-wide text-brand-gold uppercase">{dayLabel(post.dueAt)}</span>
        {shown ? <Drawn picked={shown} loaded={loaded} />
          : post.photoId ? <img src={photoUrl(post.photoId)} alt="The post's picture" className="aspect-[4/5] w-[176px] rounded-[10px] object-cover" />
            : <div className="flex aspect-[4/5] w-[176px] items-center justify-center rounded-[10px] bg-stone-100 p-3 text-center text-[13px] text-stone-600">No picture yet</div>}
        {upload.isPending && <span role="status" className="text-[13px] text-stone-600">Adding the picture…</span>}
        {draft && <button type="button" disabled={upload.isPending || !loaded} aria-expanded={swapping} onClick={() => { setMine(null); setSwapping(!swapping) }} className={plain}>Swap picture</button>}
        {draft && (
          <label className={`${plain} flex items-center justify-center ${upload.isPending || !loaded ? 'cursor-not-allowed opacity-60' : 'cursor-pointer'}`}>
            Use my photo
            <input type="file" accept="image/jpeg,image/png,image/webp" disabled={upload.isPending || !loaded} onChange={(e) => { void onMine(e) }} className="sr-only" />
          </label>
        )}
      </div>

      <div className="flex min-w-0 flex-[1_1_300px] flex-col gap-2.5">
        <div className="flex flex-wrap gap-1.5">
          {post.channels.map((c) => <span key={c} className={`rounded-full px-2.5 py-0.5 text-xs font-semibold ${channelColour[c] ?? ''}`}>{channelNames[c] ?? c}</span>)}
          {!draft && <span className="rounded-full bg-[#E1F3E8] px-2.5 py-0.5 text-xs font-bold text-[#14532D]">{statusLabel(post.status)}</span>}
        </div>
        {editing ? (
          <label className="flex flex-col gap-1.5 text-[13px] font-semibold text-stone-600">Post wording
            <textarea rows={7} value={text} maxLength={textLimits.text} onChange={(e) => setText(e.target.value)}
              className="w-full rounded-[10px] border-2 border-brand-gold p-2.5 text-[15px] leading-relaxed font-normal text-stone-900" />
          </label>
        ) : <p className="m-0 text-[15px] leading-relaxed whitespace-pre-wrap text-stone-800">{post.text}</p>}
        <div className="mt-auto flex flex-wrap gap-2">
          {draft && !editing && <button type="button" onClick={() => { setText(post.text); setEditing(true) }} className={plain}>Change words</button>}
          {editing && <button type="button" disabled={save.isPending || !text.trim() || text === post.text} onClick={() => save.mutate({ id: post.id, text: text.trim() }, { onSuccess: () => setEditing(false) })} className={primary}>{save.isPending ? 'Saving…' : 'Save words'}</button>}
          {editing && <button type="button" onClick={() => setEditing(false)} className={plain}>Cancel</button>}
          <Link to={`/admin/social/posts/${post.id}`} className={`${plain} flex items-center no-underline`}>Fine-tune with Sky →</Link>
        </div>
      </div>

      <div className="flex flex-[0_1_230px] flex-col gap-2.5 rounded-xl bg-[#fbf6ee] p-3.5">
        <span className="text-xs font-bold tracking-wide text-brand-gold uppercase">Sky suggests</span>
        <span className="font-display text-3xl leading-none font-semibold text-brand-ink">{timeLabel(post.dueAt)}</span>
        <span className="text-[13px] leading-snug text-stone-600">{timeReason(post.channels, post.dueAt)}</span>
        {draft && !moving && <button type="button" onClick={() => { setWhen(etParts(post.dueAt)); setMoving(true) }} className={plain}>Move time</button>}
        {moving && (
          <form className="flex flex-col gap-2" onSubmit={(e) => { e.preventDefault(); schedule.mutate({ id: post.id, dueAt: etToIso(when.date, when.time), channels: post.channels }, { onSuccess: () => setMoving(false) }) }}>
            <label className="flex flex-col text-[13px] font-semibold text-stone-600">Day
              <input type="date" required value={when.date} onChange={(e) => setWhen({ ...when, date: e.target.value })} className="min-h-10 rounded-[10px] border border-line bg-white px-2 text-sm text-stone-900" />
            </label>
            <label className="flex flex-col text-[13px] font-semibold text-stone-600">Time (Florida)
              <input type="time" required value={when.time} onChange={(e) => setWhen({ ...when, time: e.target.value })} className="min-h-10 rounded-[10px] border border-line bg-white px-2 text-sm text-stone-900" />
            </label>
            <div className="flex gap-2">
              <button type="submit" disabled={schedule.isPending} className={primary}>{schedule.isPending ? 'Saving…' : 'Save time'}</button>
              <button type="button" onClick={() => setMoving(false)} className={plain}>Cancel</button>
            </div>
          </form>
        )}
        {draft && (
          <button type="button" disabled={approve.isPending || !post.photoId} onClick={() => approve.mutate(post.id)}
            className="min-h-11 rounded-[10px] border-2 border-[#1f7a45] bg-white text-[15px] font-semibold text-[#1f7a45] hover:bg-[#e1f3e8] disabled:opacity-60">
            {approve.isPending ? 'Approving…' : 'Approve'}
          </button>
        )}
        {draft && !post.photoId && <span className="text-[13px] text-stone-600">Approve opens once the picture is on.</span>}
      </div>

      {mine && (
        <section aria-label="Your photo" className="flex w-full flex-col gap-2 rounded-xl border-2 border-brand-gold bg-white p-3">
          <strong className="text-sm text-brand-ink">Your photo, same words. What's in the photo? (required)</strong>
          {(Object.keys(consentLabels) as PhotoConsent[]).map((k) => (
            <label key={k} className="flex min-h-9 items-center gap-2 text-sm">
              <input type="radio" name={`mine-${post.id}`} checked={kind === k} onChange={() => setKind(k)} />{consentLabels[k]}
            </label>
          ))}
          <label className="flex min-h-9 items-center gap-2 text-sm">
            <input type="checkbox" checked={keepIt} onChange={(e) => setKeepIt(e.target.checked)} />Save to My photos so Sky can use it again
          </label>
          {keepIt && (
            <label className="flex flex-col gap-1 text-[13px] font-semibold text-stone-600">Note for Sky (what's in it, optional)
              <input value={note} maxLength={80} onChange={(e) => setNote(e.target.value)} placeholder="my first gold bracelet"
                className="min-h-10 rounded-[10px] border border-line bg-white px-2.5 text-sm font-normal text-stone-900" />
            </label>
          )}
          <div className="flex flex-wrap gap-2">
            <button type="button" disabled={!kind || upload.isPending || keep.isPending} onClick={() => kind && void attachMine(mine, kind)} className={primary}>{upload.isPending || keep.isPending ? 'Adding…' : 'Use this picture'}</button>
            <button type="button" disabled={upload.isPending} onClick={() => { setMine(null); setKind(null) }} className={plain}>Cancel</button>
          </div>
          {!kind && <span className="text-xs text-stone-600">A client photo needs their OK.</span>}
        </section>
      )}
      {swapping && <Swap post={post} loaded={loaded} library={library} busy={upload.isPending} onPick={(p, consent) => void put(p, consent)} />}
      {renderError && <p role="alert" className="w-full text-sm text-red-700">{renderError} <button type="button" onClick={() => post.picture && void put(fromPicture(post.picture))} className="underline">Try again</button></p>}
      {post.error && <p role="alert" className="w-full text-sm text-red-700">{post.error}</p>}
      {error && <p role="alert" className="w-full text-sm text-red-700">{errorMessage(error)}</p>}
    </article>
  )
}

export function PlanWeekPage() {
  const [params, setParams] = useSearchParams()
  const week = params.get('week') ?? defaultWeek(todayIso())
  const { data, isPending, isError } = useSocialWeek(week)
  const plan = usePlanWeek()
  const approveWeek = useApproveWeek()
  const fill = useFillPictures()
  const { mutate: fillWeek } = fill
  const asked = useRef('')
  const starters = useLoaded()
  const library = useLibrary()
  const mine = library.data ?? (library.isError ? [] : undefined)
  const libraryImages = useLibraryImages(mine)
  const loaded = useMemo(() => starters && libraryImages ? { ...starters, photos: { ...starters.photos, ...libraryImages } } : null, [starters, libraryImages])
  const posts = livePosts(data ?? [])
  const story = storyLine(posts)
  const ready = weekReady(posts)
  useEffect(() => {
    if (!data || asked.current === week || !needsCard(data, new Date().toISOString())) return
    asked.current = week
    fillWeek(week)
  }, [data, week, fillWeek])
  const go = (n: number) => { plan.reset(); approveWeek.reset(); setParams({ week: shiftWeek(week, n) }) }

  return (
    <div className="flex max-w-[1180px] flex-col gap-5">
      <header className="flex flex-wrap items-end gap-4">
        <div className="mr-auto flex flex-col gap-1.5">
          <span className="text-xs font-semibold tracking-wider text-brand-gold uppercase">Sky plans · you approve · Buffer posts</span>
          <h1 className="m-0 font-display text-4xl leading-tight font-semibold text-brand-ink">Week of {workWeekLabel(week)}</h1>
          <span className="text-[15px] text-stone-600">{posts.length === 0 || story ? `${storyCount} posts · Instagram + Facebook · each one comes with its picture` : `${posts.length} posts this week`}</span>
        </div>
        <div className="flex items-center gap-2">
          <button type="button" aria-label="Previous week" onClick={() => go(-1)} className={plain}>‹</button>
          <button type="button" aria-label="Next week" onClick={() => go(1)} className={plain}>›</button>
        </div>
        {ready.waiting > 0 && (
          <button type="button" disabled={!ready.ready || approveWeek.isPending} onClick={() => approveWeek.mutate(week)} className={green}>
            {approveWeek.isPending ? 'Approving…' : `✓ Approve week (${ready.waiting})`}
          </button>
        )}
      </header>

      {ready.waiting > 0 && !ready.ready && <p className="m-0 text-sm text-stone-600">Approve week opens when every post has its picture ({ready.missing} still need{ready.missing === 1 ? 's' : ''} one: use Swap picture).</p>}
      {approveWeek.isSuccess && <p role="status" className="m-0 rounded-xl bg-[#e1f3e8] p-3.5 text-[15px] text-[#14532d]">{weekResult(approveWeek.data)}</p>}
      {approveWeek.isError && <p role="alert" className="text-sm text-red-700">{errorMessage(approveWeek.error)}</p>}
      {fill.isPending && <p role="status" className="m-0 text-sm text-stone-600">Making word pictures from each post's own words…</p>}
      {fill.isError && <p role="alert" className="m-0 text-sm text-red-700">{errorMessage(fill.error)}</p>}
      {isPending && <p className="text-stone-500">Loading…</p>}
      {isError && <p className="text-red-600">Could not load this week.</p>}

      {data && posts.length === 0 && (
        <section className="flex flex-col items-start gap-3 rounded-2xl border border-line bg-white p-6">
          <p className="m-0 text-[15px] text-stone-700">No posts this week yet. Sky writes {storyCount} posts that tell one story from Monday to Friday, each with a picture, the words and a time. You read them, change what you like and approve.</p>
          <button type="button" disabled={plan.isPending} onClick={() => plan.mutate({ week, count: storyCount, story: true })} className={green}>
            {plan.isPending ? 'Sky is planning your week…' : 'Plan my week'}
          </button>
          {plan.isError && <p role="alert" className="m-0 text-sm text-red-700">{errorMessage(plan.error)}</p>}
        </section>
      )}

      {posts.length > 0 && story && (
        <section aria-label="This week's story" className="flex flex-col gap-3 rounded-2xl bg-brand-cream p-5">
          <div className="flex flex-wrap items-baseline gap-2.5">
            <span className="text-xs font-bold tracking-wider text-brand-gold uppercase">This week's story</span>
            <span className="font-display text-2xl font-medium text-brand-ink italic">{story}</span>
          </div>
          <ol className="m-0 grid list-none grid-cols-[repeat(auto-fit,minmax(150px,1fr))] gap-2 p-0">
            {posts.map((p) => (
              <li key={p.id} className="flex flex-col gap-0.5 rounded-[10px] border border-[#ecdcb8] bg-[#fffaf0] px-3 py-2.5">
                <span className="text-xs font-bold text-brand-gold">{dayShort(p.dueAt)}</span>
                <span className="text-sm text-stone-800">{p.beat || '—'}</span>
              </li>
            ))}
          </ol>
        </section>
      )}

      {posts.map((p) => <DayCard key={p.id} post={p} loaded={loaded} library={mine ?? []} />)}
    </div>
  )
}
