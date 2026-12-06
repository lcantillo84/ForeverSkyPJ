import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import type { PhotoConsent } from '../../api/social'
import { PostMaker } from '../../components/PostMaker'
import { ReadyPostGrid } from '../../components/ReadyPosts'
import { imagesFor, useLoaded } from '../../hooks/useDesignImages'
import { useUpcomingDrafts, useUploadPhoto } from '../../hooks/useSocial'
import { errorMessage } from '../../lib/http'
import { canvasPhoto, fileName, saveFile } from '../../lib/pictures'
import { designSize, drawDesign, readyPosts, type ReadyPost } from '../../lib/postDesigns'
import { consentLabels, dueLabel, postTitle } from '../../lib/social'

const plain = 'min-h-11 rounded-[10px] border border-line bg-white px-4 text-[15px] font-semibold text-stone-900 hover:border-brand-gold disabled:opacity-60'
const primary = 'min-h-11 rounded-[10px] bg-brand-gold px-4 text-[15px] font-semibold text-white hover:bg-brand-ink disabled:opacity-60'

function AddToPost({ photo, onClose }: { photo: Blob; onClose: () => void }) {
  const drafts = useUpcomingDrafts()
  const upload = useUploadPhoto()
  const [postId, setPostId] = useState('')
  const [kind, setKind] = useState<PhotoConsent | null>(null)
  const [done, setDone] = useState<{ id: string; title: string } | null>(null)
  const preview = useRef<string>('')
  const [src, setSrc] = useState('')

  useEffect(() => {
    preview.current = URL.createObjectURL(photo)
    setSrc(preview.current)
    return () => URL.revokeObjectURL(preview.current)
  }, [photo])

  const list = [...(drafts.data ?? [])].sort((a, b) => Number(Boolean(a.photoId)) - Number(Boolean(b.photoId)))
  const chosen = list.find((p) => p.id === postId)

  const put = () => {
    if (!chosen || !kind) return
    upload.mutate({ id: chosen.id, photo, consent: kind }, { onSuccess: () => setDone({ id: chosen.id, title: postTitle(chosen.text) }) })
  }

  return (
    <section aria-label="Add to a post" className="flex max-w-xl flex-col gap-3 rounded-[14px] border-2 border-brand-gold bg-white p-4">
      <div className="flex items-start gap-3">
        {src && <img src={src} alt="Your picture" className="w-24 flex-none rounded-lg border border-line" />}
        <div className="flex flex-col gap-1">
          <h2 className="m-0 text-lg font-bold text-brand-ink">Add to a post</h2>
          <span className="text-[13px] text-stone-600">Pick an upcoming draft. Posts without a photo are listed first.</span>
        </div>
      </div>
      {done ? (
        <>
          <p role="status" className="rounded-lg bg-[#E1F3E8] p-3 text-sm text-[#14532D]">Added to “{done.title}”.</p>
          <div className="flex flex-wrap gap-2">
            <Link to={`/admin/social/posts/${done.id}`} className={`${primary} flex items-center no-underline`}>Open the post</Link>
            <button type="button" onClick={onClose} className={plain}>Done</button>
          </div>
        </>
      ) : (
        <>
          {drafts.isPending && <p className="text-sm text-stone-500">Loading posts…</p>}
          {drafts.isError && <p role="alert" className="text-sm text-red-700">Could not load your posts.</p>}
          {drafts.data && list.length === 0 && <p className="text-sm text-stone-600">No upcoming drafts. Add a post on the Social page first.</p>}
          {list.length > 0 && (
            <fieldset className="flex max-h-[320px] flex-col gap-1 overflow-auto">
              <legend className="mb-1 text-[13px] font-semibold text-stone-700">Which post?</legend>
              {list.map((p) => (
                <label key={p.id} className={`flex min-h-11 cursor-pointer items-center gap-2.5 rounded-lg border px-3 py-2 text-sm ${postId === p.id ? 'border-brand-gold bg-brand-cream' : 'border-line'}`}>
                  <input type="radio" name="add-to-post" checked={postId === p.id} onChange={() => setPostId(p.id)} />
                  <span className="flex min-w-0 flex-col">
                    <span className="font-semibold text-stone-900">{postTitle(p.text)}</span>
                    <span className="text-xs text-stone-600">{dueLabel(p.dueAt)} · {p.photoId ? 'has a photo (this replaces it)' : 'needs a photo'}</span>
                  </span>
                </label>
              ))}
            </fieldset>
          )}
          <fieldset className="flex flex-col gap-1.5">
            <legend className="mb-1 text-[13px] font-semibold text-stone-700">What's in the photo? (required)</legend>
            {(Object.keys(consentLabels) as PhotoConsent[]).map((k) => (
              <label key={k} className="flex min-h-9 items-center gap-2 text-sm">
                <input type="radio" name="add-to-post-consent" checked={kind === k} onChange={() => setKind(k)} />{consentLabels[k]}
              </label>
            ))}
          </fieldset>
          <div className="flex flex-wrap gap-2">
            <button type="button" disabled={!chosen || !kind || upload.isPending} onClick={put} className={primary}>{upload.isPending ? 'Adding…' : 'Put it on this post'}</button>
            <button type="button" onClick={onClose} className={plain}>Cancel</button>
          </div>
          {upload.isError && <p role="alert" className="text-sm text-red-700">{errorMessage(upload.error)}</p>}
        </>
      )}
    </section>
  )
}

export function PictureMakerPage() {
  const loaded = useLoaded()
  const [open, setOpen] = useState<{ post?: ReadyPost; n: number }>({ n: 0 })
  const [made, setMade] = useState<Blob | null>(null)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const editor = useRef<HTMLElement>(null)
  const adding = useRef<HTMLDivElement>(null)

  const openPost = (post?: ReadyPost) => {
    setMade(null)
    setOpen((o) => ({ post, n: o.n + 1 }))
    editor.current?.scrollIntoView({ behavior: 'smooth', block: 'start' })
  }

  useEffect(() => { if (made) adding.current?.scrollIntoView({ behavior: 'smooth', block: 'start' }) }, [made])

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
        <p className="m-0 text-[15px] text-stone-600">Tap a ready post to change the words or the photo. Then press “Add to a post” to put it on one of your drafts, or download it.</p>
      </header>
      <section aria-label="Ready posts" className="flex flex-col gap-3">
        <div className="flex flex-wrap items-center gap-2">
          <h2 className="m-0 mr-auto text-lg font-bold text-brand-ink">Ready posts</h2>
          <button type="button" onClick={() => openPost()} className={plain}>Start blank</button>
          <button type="button" disabled={!loaded || saving} onClick={() => { downloadAll().catch(() => undefined) }} className={plain}>{saving ? 'Saving…' : 'Download all'}</button>
        </div>
        {error && <p role="alert" className="text-sm text-red-700">{error}</p>}
        <ReadyPostGrid loaded={loaded} picked={open.post?.name} onOpen={openPost} />
      </section>
      <section ref={editor} aria-label="Picture maker" className="flex max-w-xl scroll-mt-4 flex-col gap-2 rounded-[14px] border border-line bg-white p-4">
        <h2 className="m-0 text-lg font-bold text-brand-ink">{open.post ? open.post.name : 'Your picture'}</h2>
        <PostMaker key={open.n} start={open.post} useLabel="Add to a post" onUse={setMade} />
      </section>
      {made && <div ref={adding} className="scroll-mt-4"><AddToPost key={open.n} photo={made} onClose={() => setMade(null)} /></div>}
    </div>
  )
}
