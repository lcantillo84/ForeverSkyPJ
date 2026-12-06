import { useEffect, useRef, useState } from 'react'
import { PostMaker } from '../../components/PostMaker'
import { canvasPhoto, fileName, loadImage, saveFile } from '../../lib/pictures'
import { designSize, drawDesign, loadDesignFonts, photoPath, readyPosts, sunstonePhotos, type ReadyPost } from '../../lib/postDesigns'

const plain = 'min-h-11 rounded-[10px] border border-line bg-white px-4 text-[15px] font-semibold text-stone-900 hover:border-brand-gold disabled:opacity-60'
const primary = 'min-h-11 rounded-[10px] bg-brand-gold px-4 text-[15px] font-semibold text-white hover:bg-brand-ink disabled:opacity-60'
const scale = 0.25

type Loaded = { logo: HTMLImageElement | null; photos: Record<string, HTMLImageElement | null> }

function useLoaded() {
  const [loaded, setLoaded] = useState<Loaded | null>(null)
  useEffect(() => {
    let live = true
    Promise.all([loadDesignFonts(), loadImage('/brand/logo-full.png'), ...sunstonePhotos.map((n) => loadImage(photoPath(n)))])
      .then(([, logo, ...photos]) => { if (live) setLoaded({ logo: logo ?? null, photos: Object.fromEntries(sunstonePhotos.map((n, i) => [n, photos[i] ?? null])) }) })
      .catch(() => { if (live) setLoaded({ logo: null, photos: {} }) })
    return () => { live = false }
  }, [])
  return loaded
}

const imagesFor = (post: ReadyPost, loaded: Loaded) => ({ photo: post.photo ? loaded.photos[post.photo] ?? null : null, logo: loaded.logo })

function ReadyCard({ post, loaded, onOpen }: { post: ReadyPost; loaded: Loaded | null; onOpen: () => void }) {
  const canvas = useRef<HTMLCanvasElement>(null)
  useEffect(() => {
    const ctx = canvas.current?.getContext('2d')
    if (!ctx || !loaded) return
    ctx.setTransform(scale, 0, 0, scale, 0, 0)
    drawDesign(ctx, post.state, imagesFor(post, loaded))
  }, [post, loaded])
  return (
    <button type="button" onClick={onOpen} className="flex flex-col gap-1.5 rounded-xl border border-line bg-white p-2 text-left hover:border-brand-gold">
      <canvas ref={canvas} width={designSize.width * scale} height={designSize.height * scale} aria-hidden="true" className="aspect-[4/5] w-full rounded-lg bg-stone-100" />
      <span className="text-[13px] font-semibold text-brand-ink">{post.name}</span>
    </button>
  )
}

export function PictureMakerPage() {
  const loaded = useLoaded()
  const [open, setOpen] = useState<{ post?: ReadyPost; n: number }>({ n: 0 })
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const editor = useRef<HTMLElement>(null)

  const openPost = (post?: ReadyPost) => {
    setOpen((o) => ({ post, n: o.n + 1 }))
    editor.current?.scrollIntoView({ behavior: 'smooth', block: 'start' })
  }

  const downloadAll = async () => {
    if (!loaded) return
    setSaving(true)
    setError('')
    try {
      const c = document.createElement('canvas')
      c.width = designSize.width
      c.height = designSize.height
      const ctx = c.getContext('2d')
      if (!ctx) throw new Error('Could not make the pictures.')
      for (const post of readyPosts) {
        drawDesign(ctx, post.state, imagesFor(post, loaded))
        saveFile(await canvasPhoto(c), fileName(post.name))
        await new Promise((r) => setTimeout(r, 400))
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not make the pictures.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="flex flex-col gap-5">
      <header className="flex flex-col gap-1.5">
        <span className="text-xs font-semibold tracking-wider text-brand-gold uppercase">Pictures with text</span>
        <h1 className="text-3xl font-bold text-brand-ink">Picture maker</h1>
        <p className="m-0 text-[15px] text-stone-600">Tap a ready post to change the words or the photo, then download it. To put a picture on a post, open the post and press “Make a picture with text”.</p>
      </header>
      <section aria-label="Ready posts" className="flex flex-col gap-3">
        <div className="flex flex-wrap items-center gap-2">
          <h2 className="m-0 mr-auto text-lg font-bold text-brand-ink">Ready posts</h2>
          <button type="button" onClick={() => openPost()} className={plain}>Start blank</button>
          <button type="button" disabled={!loaded || saving} onClick={() => { downloadAll().catch(() => undefined) }} className={primary}>{saving ? 'Saving…' : 'Download all'}</button>
        </div>
        {error && <p role="alert" className="text-sm text-red-700">{error}</p>}
        <div className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-4">
          {readyPosts.map((post) => <ReadyCard key={post.name} post={post} loaded={loaded} onOpen={() => openPost(post)} />)}
        </div>
      </section>
      <section ref={editor} aria-label="Picture maker" className="flex max-w-xl scroll-mt-4 flex-col gap-2 rounded-[14px] border border-line bg-white p-4">
        <h2 className="m-0 text-lg font-bold text-brand-ink">{open.post ? open.post.name : 'Your picture'}</h2>
        <PostMaker key={open.n} start={open.post} />
      </section>
    </div>
  )
}
