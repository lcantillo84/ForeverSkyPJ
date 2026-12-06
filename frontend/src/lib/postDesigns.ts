export const designSize = { width: 1080, height: 1350 }

export type DesignId = 'photoTitle' | 'photoCard' | 'pov' | 'poll' | 'quote' | 'follow'
export type Colour = 'cream' | 'white' | 'gold' | 'blush' | 'sage' | 'ink'

export interface DesignField { key: string; label: string; long?: boolean }

export interface Design {
  id: DesignId
  name: string
  photo: boolean
  colour: boolean
  fields: DesignField[]
  start: Record<string, string>
}

export interface DesignState {
  design: DesignId
  text: Record<string, string>
  colour: Colour
  zoom: number
  x: number
  y: number
}

export const colours: Record<Colour, { label: string; bg: string; text: string; star: string; sub: string; body: string }> = {
  cream: { label: 'Cream', bg: '#f8f0de', text: '#6e4f0e', star: '#c4941c', sub: '#8a6511', body: '#44403c' },
  white: { label: 'White', bg: '#fdf9f5', text: '#6e4f0e', star: '#c4941c', sub: '#8a6511', body: '#44403c' },
  gold: { label: 'Gold', bg: '#8a6511', text: '#fdf9f5', star: '#f3dfa6', sub: '#f3dfa6', body: '#fdf9f5' },
  blush: { label: 'Blush', bg: '#f2e2d9', text: '#6e4f0e', star: '#b5838d', sub: '#8a6511', body: '#44403c' },
  sage: { label: 'Sage', bg: '#5c7a6b', text: '#fdf9f5', star: '#f3dfa6', sub: '#f3dfa6', body: '#fdf9f5' },
  ink: { label: 'Dark', bg: '#3b2a08', text: '#f8f0de', star: '#c4941c', sub: '#d9b45a', body: '#f8f0de' },
}

export const designs: Design[] = [
  { id: 'photoTitle', name: 'Photo + big title', photo: true, colour: false,
    fields: [{ key: 'kicker', label: 'Small line on top' }, { key: 'title', label: 'Big title' }, { key: 'accent', label: 'Italic line' }],
    start: { kicker: 'My first official welds', title: 'The first two', accent: 'of many ✦' } },
  { id: 'photoCard', name: 'Photo + text panel', photo: true, colour: false,
    fields: [{ key: 'title', label: 'Big title' }, { key: 'accent', label: 'Italic line' }, { key: 'body', label: 'Text', long: true }],
    start: { title: 'No clasp', accent: 'just a tiny weld', body: 'A dainty chain, fitted to you and closed with a tiny weld.' } },
  { id: 'pov', name: 'POV text on photo', photo: true, colour: false,
    fields: [{ key: 'text', label: 'Text', long: true }],
    start: { text: "POV: you're a mom on a break from tech… and you just welded your first anklet" } },
  { id: 'poll', name: 'Photo + question', photo: true, colour: false,
    fields: [{ key: 'title', label: 'Question' }, { key: 'sub', label: 'Small line' }],
    start: { title: 'Silver, rose or gold?', sub: 'Tell me your pick in the comments ↓' } },
  { id: 'quote', name: 'Coloured background + words', photo: false, colour: true,
    fields: [{ key: 'quote', label: 'Words', long: true }, { key: 'sub', label: 'Small line at the bottom' }],
    start: { quote: 'Small steps still count.', sub: 'DAY BY DAY ✦ FOREVER SKY' } },
  { id: 'follow', name: 'Logo + follow', photo: false, colour: true,
    fields: [{ key: 'title', label: 'Big title' }, { key: 'accent', label: 'Italic line' }, { key: 'body', label: 'Text', long: true }, { key: 'foot', label: 'Bottom line' }],
    start: { title: 'Follow', accent: 'my journey', body: "I'm a mom and a software developer learning permanent jewelry from scratch.", foot: 'DELRAY BEACH ✦ BOCA RATON' } },
]

export const designById = (id: DesignId) => designs.find((d) => d.id === id) ?? designs[0]

export const startState = (id: DesignId = 'photoTitle'): DesignState => ({ design: id, text: { ...designById(id).start }, colour: 'cream', zoom: 1, x: 50, y: 50 })

export function coverRect(imageWidth: number, imageHeight: number, width: number, height: number, zoom = 1, x = 50, y = 50) {
  const scale = Math.max(width / imageWidth, height / imageHeight) * Math.max(1, zoom)
  const w = imageWidth * scale
  const h = imageHeight * scale
  return { x: -(w - width) * (x / 100), y: -(h - height) * (y / 100), width: w, height: h }
}

export function wrapLines(text: string, maxWidth: number, measure: (s: string) => number) {
  const out: string[] = []
  for (const para of text.split('\n')) {
    let line = ''
    for (const word of para.split(' ').filter(Boolean)) {
      const next = line ? `${line} ${word}` : word
      if (measure(next) > maxWidth && line) {
        out.push(line)
        line = word
      } else line = next
    }
    out.push(line)
  }
  while (out.length > 1 && out[out.length - 1] === '') out.pop()
  return out
}

const serif = '"Cormorant Garamond", Georgia, serif'
const sans = 'Inter, system-ui, sans-serif'
const fontsNeeded = [`600 100px ${serif}`, `italic 500 100px ${serif}`, `italic 600 100px ${serif}`, `400 36px ${sans}`, `500 30px ${sans}`, `600 50px ${sans}`]

export async function loadDesignFonts() {
  if (typeof document === 'undefined' || !document.fonts) return
  await Promise.race([Promise.all(fontsNeeded.map((f) => document.fonts.load(f))), new Promise((r) => setTimeout(r, 4000))])
}

type Ctx = CanvasRenderingContext2D
type Images = { photo: CanvasImageSource & { width: number; height: number } | null; logo: CanvasImageSource & { width: number; height: number } | null }
const { width: W, height: H } = designSize

function setFont(ctx: Ctx, font: string, spacing = 0) {
  ctx.font = font
  if ('letterSpacing' in ctx) ctx.letterSpacing = `${spacing}px`
}

function lines(ctx: Ctx, list: string[], x: number, y: number, lh: number, align: CanvasTextAlign = 'center') {
  ctx.textAlign = align
  list.forEach((l, i) => ctx.fillText(l, x, y + i * lh))
  return y + list.length * lh
}

function wrap(ctx: Ctx, text: string, max: number) {
  return wrapLines(text ?? '', max, (s) => ctx.measureText(s).width)
}

function star(ctx: Ctx, cx: number, cy: number, r: number, colour: string) {
  const k = r * 0.22
  ctx.save()
  ctx.fillStyle = colour
  ctx.beginPath()
  ctx.moveTo(cx, cy - r)
  ctx.quadraticCurveTo(cx + k, cy - k, cx + r, cy)
  ctx.quadraticCurveTo(cx + k, cy + k, cx, cy + r)
  ctx.quadraticCurveTo(cx - k, cy + k, cx - r, cy)
  ctx.quadraticCurveTo(cx - k, cy - k, cx, cy - r)
  ctx.fill()
  ctx.restore()
}

function photo(ctx: Ctx, s: DesignState, img: Images['photo'], x: number, y: number, w: number, h: number) {
  if (!img) {
    ctx.fillStyle = '#e7e0d4'
    ctx.fillRect(x, y, w, h)
    setFont(ctx, `500 34px ${sans}`)
    ctx.fillStyle = '#78716c'
    lines(ctx, ['Choose your photo'], x + w / 2, y + h / 2, 0)
    return
  }
  const r = coverRect(img.width, img.height, w, h, s.zoom, s.x, s.y)
  ctx.save()
  ctx.beginPath()
  ctx.rect(x, y, w, h)
  ctx.clip()
  ctx.drawImage(img, x + r.x, y + r.y, r.width, r.height)
  ctx.restore()
}

const draw: Record<DesignId, (ctx: Ctx, s: DesignState, img: Images) => void> = {
  photoTitle(ctx, s, img) {
    photo(ctx, s, img.photo, 0, 0, W, H)
    const g = ctx.createLinearGradient(0, H * 0.35, 0, H)
    g.addColorStop(0, 'rgba(40,28,8,0)')
    g.addColorStop(1, 'rgba(40,28,8,0.6)')
    ctx.fillStyle = g
    ctx.fillRect(0, 0, W, H)
    const x = 90
    const max = W - 180
    setFont(ctx, `italic 500 104px ${serif}`)
    const acc = wrap(ctx, s.text.accent, max).filter(Boolean)
    setFont(ctx, `600 118px ${serif}`, 4)
    const tit = wrap(ctx, (s.text.title ?? '').toUpperCase(), max).filter(Boolean)
    let y = H - 190 - acc.length * 104 - tit.length * 112 + 90
    if (s.text.kicker) {
      setFont(ctx, `500 30px ${sans}`, 5)
      ctx.fillStyle = '#f3dfa6'
      lines(ctx, [s.text.kicker.toUpperCase()], x + 4, y - 120, 0, 'left')
    }
    setFont(ctx, `600 118px ${serif}`, 4)
    ctx.fillStyle = '#fdf9f5'
    y = lines(ctx, tit, x, y, 112, 'left')
    setFont(ctx, `italic 500 104px ${serif}`)
    ctx.fillStyle = '#f3dfa6'
    lines(ctx, acc, x + 4, y - 6, 104, 'left')
  },
  photoCard(ctx, s, img) {
    const ph = 720
    ctx.fillStyle = '#fdf9f5'
    ctx.fillRect(0, 0, W, H)
    photo(ctx, s, img.photo, 0, 0, W, ph)
    star(ctx, W / 2, ph, 30, '#c4941c')
    setFont(ctx, `600 92px ${serif}`, 3)
    ctx.fillStyle = '#6e4f0e'
    let y = lines(ctx, wrap(ctx, (s.text.title ?? '').toUpperCase(), 900), W / 2, ph + 140, 90)
    setFont(ctx, `italic 500 78px ${serif}`)
    ctx.fillStyle = '#8a6511'
    if (s.text.accent) y = lines(ctx, wrap(ctx, s.text.accent, 900), W / 2, y - 6, 78)
    setFont(ctx, `400 36px ${sans}`)
    ctx.fillStyle = '#44403c'
    lines(ctx, wrap(ctx, s.text.body, 840), W / 2, y + 44, 54)
    if (s.text.page) {
      setFont(ctx, `500 26px ${sans}`, 3)
      ctx.fillStyle = '#a8a29e'
      ctx.textAlign = 'right'
      ctx.fillText(s.text.page, W - 60, H - 50)
      ctx.textAlign = 'center'
    }
  },
  pov(ctx, s, img) {
    photo(ctx, s, img.photo, 0, 0, W, H)
    setFont(ctx, `600 50px ${sans}`)
    const t = wrap(ctx, s.text.text, 820)
    const lh = 66
    const bh = t.length * lh + 70
    const by = H - bh - 140
    ctx.save()
    ctx.shadowColor = 'rgba(0,0,0,0.18)'
    ctx.shadowBlur = 30
    ctx.fillStyle = 'rgba(255,255,255,0.96)'
    ctx.beginPath()
    ctx.roundRect(90, by, W - 180, bh, 28)
    ctx.fill()
    ctx.restore()
    ctx.fillStyle = '#1c1917'
    lines(ctx, t, W / 2, by + 85, lh)
  },
  poll(ctx, s, img) {
    const band = 330
    photo(ctx, s, img.photo, 0, 0, W, H - band)
    ctx.fillStyle = '#fdf9f5'
    ctx.fillRect(0, H - band, W, band)
    star(ctx, W / 2, H - band, 30, '#c4941c')
    setFont(ctx, `italic 600 92px ${serif}`)
    ctx.fillStyle = '#6e4f0e'
    const t = wrap(ctx, s.text.title, 940)
    const y = lines(ctx, t, W / 2, H - band + 130 - (t.length - 1) * 30, 90)
    setFont(ctx, `400 36px ${sans}`)
    ctx.fillStyle = '#44403c'
    lines(ctx, [s.text.sub ?? ''], W / 2, y + 20, 0)
  },
  quote(ctx, s) {
    const k = colours[s.colour]
    ctx.fillStyle = k.bg
    ctx.fillRect(0, 0, W, H)
    ctx.globalAlpha = 0.5
    ctx.strokeStyle = k.star
    ctx.lineWidth = 2
    ctx.strokeRect(50, 50, W - 100, H - 100)
    ctx.globalAlpha = 1
    setFont(ctx, `italic 500 110px ${serif}`)
    ctx.fillStyle = k.text
    const q = wrap(ctx, s.text.quote, 860)
    const lh = 118
    const top = H / 2 - (q.length * lh) / 2 + 80
    star(ctx, W / 2, top - 170, 40, k.star)
    lines(ctx, q, W / 2, top, lh)
    setFont(ctx, `500 28px ${sans}`, 6)
    ctx.fillStyle = k.sub
    lines(ctx, [s.text.sub ?? ''], W / 2, H - 140, 0)
  },
  follow(ctx, s, img) {
    const k = colours[s.colour]
    ctx.fillStyle = k.bg
    ctx.fillRect(0, 0, W, H)
    if (img.logo) {
      const lw = 560
      ctx.drawImage(img.logo, (W - lw) / 2, 150, lw, (lw * img.logo.height) / img.logo.width)
    }
    setFont(ctx, `600 100px ${serif}`, 4)
    ctx.fillStyle = k.text
    let y = lines(ctx, wrap(ctx, (s.text.title ?? '').toUpperCase(), 900), W / 2, 760, 96)
    setFont(ctx, `italic 500 88px ${serif}`)
    ctx.fillStyle = k.sub
    y = lines(ctx, wrap(ctx, s.text.accent, 900), W / 2, y - 6, 88)
    setFont(ctx, `400 36px ${sans}`)
    ctx.fillStyle = k.body
    lines(ctx, wrap(ctx, s.text.body, 820), W / 2, y + 40, 54)
    setFont(ctx, `500 26px ${sans}`, 5)
    const foot = s.text.foot ?? ''
    if (foot) {
      const half = ctx.measureText(foot).width / 2 + 30
      ctx.strokeStyle = k.star
      ctx.lineWidth = 2
      ctx.beginPath()
      ctx.moveTo(110, H - 150)
      ctx.lineTo(W / 2 - half, H - 150)
      ctx.moveTo(W / 2 + half, H - 150)
      ctx.lineTo(W - 110, H - 150)
      ctx.stroke()
    }
    ctx.fillStyle = k.sub
    lines(ctx, [foot], W / 2, H - 141, 0)
  },
}

export function drawDesign(ctx: Ctx, state: DesignState, images: Images) {
  ctx.clearRect(0, 0, W, H)
  draw[state.design](ctx, state, images)
}

export const sunstonePhotos = ['three-chains', 'wrist-bowl', 'wrist-stripes', 'leather-patch', 'snip', 'my-welder', 'my-kit']
export const photoPath = (name: string) => `/post-photos/${name}.jpg`

export interface ReadyPost { name: string; photo: string | null; state: DesignState }

const ready = (name: string, design: DesignId, text: Record<string, string>, more: Partial<Pick<DesignState, 'colour' | 'zoom' | 'x' | 'y'>> = {}, photo: string | null = null): ReadyPost =>
  ({ name, photo, state: { ...startState(design), text: { ...text }, ...more } })

export const readyPosts: ReadyPost[] = [
  ready('The first two of many', 'photoTitle', { kicker: 'My first official welds', title: 'The first two', accent: 'of many ✦' }, { y: 40 }, 'three-chains'),
  ready('What is permanent jewelry?', 'photoTitle', { kicker: 'Forever Sky ✦ 101', title: 'What is', accent: 'permanent jewelry?' }, { zoom: 1.35, x: 60, y: 42 }, 'wrist-bowl'),
  ready('No clasp', 'photoCard', { title: 'No clasp', accent: 'just a tiny weld', body: 'A dainty chain is fitted to your wrist, cut to your size and closed with a tiny weld. Nothing to open, nothing to lose.', page: '2 / 5' }, { y: 45 }, 'wrist-stripes'),
  ready('Does it hurt?', 'photoCard', { title: 'Does it hurt?', accent: 'not at all', body: 'A soft leather patch sits between the chain and your skin, and the weld takes a split second.', page: '3 / 5' }, { y: 55 }, 'leather-patch'),
  ready('Can it come off?', 'photoCard', { title: 'Can it come off?', accent: 'yes, easily', body: 'Snip it at the little connecting ring. Keep your chain and it can be welded back on later.', page: '4 / 5' }, { y: 55 }, 'snip'),
  ready('Follow my journey', 'follow', { title: 'Follow', accent: 'my journey', body: "I'm a mom and a software developer learning permanent jewelry from scratch. First bracelets coming soon to Delray Beach and Boca Raton!", foot: 'DELRAY BEACH ✦ BOCA RATON' }, { colour: 'white' }),
  ready('Silver, rose or gold?', 'poll', { title: 'Silver, rose or gold?', sub: 'Tell me your pick in the comments ↓' }, { y: 30 }, 'three-chains'),
  ready('POV: my welder', 'pov', { text: "POV: you're a mom on a break from tech… and you just bought a jewelry welder" }, {}, 'my-welder'),
  ready('Small steps', 'quote', { quote: 'Small steps\nstill count.', sub: 'DAY BY DAY ✦ FOREVER SKY' }, { colour: 'cream' }),
  ready('Meant to be forever', 'quote', { quote: 'Some things are meant to be forever.', sub: 'FOREVER SKY ✦ PERMANENT JEWELRY' }, { colour: 'gold' }),
  ready('Trying anyway', 'quote', { quote: 'Not sure if this will work. Trying anyway.', sub: 'WEEK ONE ✦ FOREVER SKY' }, { colour: 'blush' }),
]
