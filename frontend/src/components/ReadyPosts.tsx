import { useEffect, useRef } from 'react'
import { imagesFor, type Loaded } from '../hooks/useDesignImages'
import { designSize, drawDesign, readyPosts, type ReadyPost } from '../lib/postDesigns'

const scale = 0.25

function ReadyCard({ post, loaded, picked, onOpen }: { post: ReadyPost; loaded: Loaded | null; picked: boolean; onOpen: () => void }) {
  const canvas = useRef<HTMLCanvasElement>(null)
  useEffect(() => {
    const ctx = canvas.current?.getContext('2d')
    if (!ctx || !loaded) return
    ctx.setTransform(scale, 0, 0, scale, 0, 0)
    drawDesign(ctx, post.state, imagesFor(post, loaded))
  }, [post, loaded])
  return (
    <button type="button" onClick={onOpen} aria-pressed={picked}
      className={`flex flex-col gap-1.5 rounded-xl border bg-white p-2 text-left hover:border-brand-gold ${picked ? 'border-brand-gold ring-2 ring-brand-cream' : 'border-line'}`}>
      <canvas ref={canvas} width={designSize.width * scale} height={designSize.height * scale} aria-hidden="true" className="aspect-[4/5] w-full rounded-lg bg-stone-100" />
      <span className="text-[13px] font-semibold text-brand-ink">{post.name}</span>
    </button>
  )
}

export function ReadyPostGrid({ loaded, picked, onOpen, small }: { loaded: Loaded | null; picked?: string; onOpen: (post: ReadyPost) => void; small?: boolean }) {
  return (
    <div className={`grid gap-3 ${small ? 'grid-cols-3 sm:grid-cols-4' : 'grid-cols-2 sm:grid-cols-3 lg:grid-cols-4'}`}>
      {readyPosts.map((post) => <ReadyCard key={post.name} post={post} loaded={loaded} picked={picked === post.name} onOpen={() => onOpen(post)} />)}
    </div>
  )
}
