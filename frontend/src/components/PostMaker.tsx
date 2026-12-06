import { useEffect, useRef, useState, type ChangeEvent } from 'react'
import { colours, designById, designs, designSize, drawDesign, loadDesignFonts, startState, type Colour, type DesignId, type DesignState } from '../lib/postDesigns'

const maxBytes = 2 * 1024 * 1024
const field = 'min-h-11 w-full rounded-[10px] border border-line bg-white px-3 text-base text-stone-900'
const plain = 'flex min-h-11 items-center rounded-[10px] border border-line bg-white px-4 text-[15px] font-semibold text-stone-900 hover:border-brand-gold disabled:opacity-60'
const primary = 'min-h-11 rounded-[10px] bg-brand-gold px-4 text-[15px] font-semibold text-white hover:bg-brand-ink disabled:opacity-60'

type Picture = ImageBitmap | HTMLImageElement

function loadLogo() {
  return new Promise<HTMLImageElement | null>((resolve) => {
    const img = new Image()
    img.onload = () => resolve(img)
    img.onerror = () => resolve(null)
    img.src = '/brand/logo-full.png'
  })
}

function toJpeg(canvas: HTMLCanvasElement, quality: number) {
  return new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', quality))
}

async function canvasPhoto(canvas: HTMLCanvasElement) {
  for (const quality of [0.9, 0.82, 0.72]) {
    const blob = await toJpeg(canvas, quality)
    if (blob && blob.size <= maxBytes) return blob
  }
  throw new Error('The picture is too big. Try a simpler photo.')
}

export function PostMaker({ onUse, busy, useLabel = 'Use this picture' }: { onUse?: (photo: Blob) => void; busy?: boolean; useLabel?: string }) {
  const canvas = useRef<HTMLCanvasElement>(null)
  const [state, setState] = useState<DesignState>(() => startState())
  const [picture, setPicture] = useState<Picture | null>(null)
  const [logo, setLogo] = useState<HTMLImageElement | null>(null)
  const [ready, setReady] = useState(false)
  const [error, setError] = useState('')
  const design = designById(state.design)

  useEffect(() => {
    let live = true
    Promise.all([loadDesignFonts(), loadLogo()]).then(([, img]) => { if (live) { setLogo(img); setReady(true) } }).catch(() => { if (live) setReady(true) })
    return () => { live = false }
  }, [])

  useEffect(() => {
    const ctx = canvas.current?.getContext('2d')
    if (ctx && ready) drawDesign(ctx, state, { photo: picture, logo })
  }, [state, picture, logo, ready])

  const pickDesign = (id: DesignId) => setState((s) => ({ ...startState(id), colour: s.colour }))
  const setText = (key: string, value: string) => setState((s) => ({ ...s, text: { ...s.text, [key]: value } }))
  const setNumber = (key: 'zoom' | 'x' | 'y', value: number) => setState((s) => ({ ...s, [key]: value }))

  const onPhoto = async (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0]
    e.target.value = ''
    if (!file) return
    setError('')
    try {
      setPicture(await createImageBitmap(file, { imageOrientation: 'from-image' }))
      setState((s) => ({ ...s, zoom: 1, x: 50, y: 50 }))
    } catch {
      setError('Could not open that photo. Try a JPEG or PNG.')
    }
  }

  const make = async () => {
    if (!canvas.current) return
    setError('')
    try { return await canvasPhoto(canvas.current) } catch (err) { setError(err instanceof Error ? err.message : 'Could not make the picture.') }
  }

  const use = async () => { const blob = await make(); if (blob) onUse?.(blob) }

  const download = async () => {
    const blob = await make()
    if (!blob) return
    const a = document.createElement('a')
    a.href = URL.createObjectURL(blob)
    a.download = `forever-sky-${state.design}.jpg`
    a.click()
    setTimeout(() => URL.revokeObjectURL(a.href), 4000)
  }

  const missingPhoto = design.photo && !picture

  return (
    <div className="flex flex-col gap-3">
      <label className="flex flex-col gap-1 text-[13px] font-semibold text-stone-600">Design
        <select value={state.design} onChange={(e) => pickDesign(e.target.value as DesignId)} className={field}>
          {designs.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
        </select>
      </label>
      <canvas ref={canvas} width={designSize.width} height={designSize.height} aria-label="Picture preview"
        className="aspect-[4/5] w-full max-w-[340px] self-center rounded-xl border border-line bg-stone-100" />
      {design.photo && (
        <div className="flex flex-col gap-2">
          <label className={`${plain} w-fit cursor-pointer`}>
            {picture ? 'Change photo' : 'Choose your photo'}
            <input type="file" accept="image/*" onChange={(e) => { onPhoto(e).catch(() => undefined) }} className="sr-only" />
          </label>
          {picture && (
            <div className="grid grid-cols-[auto_1fr] items-center gap-x-3 gap-y-1 text-[13px] text-stone-600">
              <span>Zoom</span><input type="range" min={1} max={3} step={0.01} value={state.zoom} onChange={(e) => setNumber('zoom', Number(e.target.value))} aria-label="Zoom" />
              <span>Left ↔ right</span><input type="range" min={0} max={100} value={state.x} onChange={(e) => setNumber('x', Number(e.target.value))} aria-label="Move left or right" />
              <span>Up ↕ down</span><input type="range" min={0} max={100} value={state.y} onChange={(e) => setNumber('y', Number(e.target.value))} aria-label="Move up or down" />
            </div>
          )}
        </div>
      )}
      {design.colour && (
        <label className="flex flex-col gap-1 text-[13px] font-semibold text-stone-600">Background colour
          <select value={state.colour} onChange={(e) => setState((s) => ({ ...s, colour: e.target.value as Colour }))} className={field}>
            {(Object.keys(colours) as Colour[]).map((c) => <option key={c} value={c}>{colours[c].label}</option>)}
          </select>
        </label>
      )}
      {design.fields.map((f) => (
        <label key={f.key} className="flex flex-col gap-1 text-[13px] font-semibold text-stone-600">{f.label}
          {f.long
            ? <textarea rows={3} value={state.text[f.key] ?? ''} onChange={(e) => setText(f.key, e.target.value)} className={`${field} py-2`} />
            : <input value={state.text[f.key] ?? ''} onChange={(e) => setText(f.key, e.target.value)} className={field} />}
        </label>
      ))}
      <div className="flex flex-wrap gap-2">
        {onUse && <button type="button" disabled={busy || missingPhoto || !ready} onClick={() => { use().catch(() => undefined) }} className={primary}>{busy ? 'Saving…' : useLabel}</button>}
        <button type="button" disabled={missingPhoto || !ready} onClick={() => { download().catch(() => undefined) }} className={onUse ? plain : primary}>Download</button>
      </div>
      {missingPhoto && <span className="text-[13px] text-stone-600">Choose your photo first.</span>}
      {error && <p role="alert" className="text-sm text-red-700">{error}</p>}
    </div>
  )
}
