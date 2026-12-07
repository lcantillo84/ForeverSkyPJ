import type { LibraryPhoto, PhotoConsent, SocialPicture, SocialPost } from '../api/social'
import { canvasPhoto } from './pictures'
import { colours, designs, designSize, drawDesign, startState, type Colour, type DesignId, type DesignState } from './postDesigns'
import { aims, channelLabel, etParts, weekStart } from './social'

const zone = 'America/New_York'
const day = 86_400_000
const known = designs.map((d) => d.id) as string[]

export const storyCount = 5

export function pictureState(picture: SocialPicture): DesignState {
  const id = (known.includes(picture.design) ? picture.design : 'photoCard') as DesignId
  const base = startState(id)
  const p = { kicker: picture.kicker.trim(), title: picture.title.trim(), accent: picture.accent.trim(), body: picture.body.trim() }
  const text: Record<DesignId, Record<string, string>> = {
    photoTitle: { kicker: p.kicker, title: p.title, accent: p.accent },
    photoCard: { title: p.title, accent: p.accent, body: p.body },
    pov: { text: p.body || p.title },
    poll: { title: p.title || p.body, sub: p.title ? p.body : '' },
    quote: { quote: p.body || p.title, sub: p.kicker || base.text.sub },
    follow: { title: p.title, accent: p.accent, body: p.body, foot: base.text.foot },
  }
  const colour = picture.colour && Object.hasOwn(colours, picture.colour) ? picture.colour as Colour : base.colour
  return { ...base, text: text[id], colour }
}

export function swapPhoto(picture: SocialPicture | null | undefined, photo: string): SocialPicture {
  const base = picture ?? { design: 'photoTitle', photo, kicker: '', title: '', accent: '', body: '' }
  const design = designs.find((d) => d.id === base.design)?.photo ? base.design : 'photoCard'
  return { ...base, design, photo }
}

export const ownPhotoState = (picture: SocialPicture | null | undefined): DesignState => pictureState(swapPhoto(picture, ''))

export const consentFor = (photo: string | null | undefined, library: LibraryPhoto[] | undefined): PhotoConsent =>
  library?.find((p) => p.name === photo)?.consent ?? 'Product'

export function defaultWeek(todayIso: string) {
  const weekday = new Date(`${todayIso}T00:00:00Z`).getUTCDay()
  const monday = weekStart(todayIso)
  return weekday === 0 || weekday === 6 ? new Date(Date.parse(`${monday}T00:00:00Z`) + 7 * day).toISOString().slice(0, 10) : monday
}

export function workWeekLabel(iso: string) {
  const start = new Date(`${weekStart(iso)}T00:00:00Z`)
  const end = new Date(start.getTime() + (storyCount - 1) * day)
  const fmt = (d: Date, opts: Intl.DateTimeFormatOptions) => d.toLocaleDateString('en-US', { timeZone: 'UTC', ...opts })
  return `${fmt(start, { month: 'short', day: 'numeric' })} – ${fmt(end, start.getUTCMonth() === end.getUTCMonth() ? { day: 'numeric' } : { month: 'short', day: 'numeric' })}`
}

export const dayShort = (iso: string) => new Date(iso).toLocaleDateString('en-US', { timeZone: zone, weekday: 'short' })

export const dayLabel = (iso: string) => new Date(iso).toLocaleDateString('en-US', { timeZone: zone, weekday: 'short', month: 'short', day: 'numeric' }).replace(',', ' ·')

export const timeLabel = (iso: string) => new Date(iso).toLocaleTimeString('en-US', { timeZone: zone, hour: 'numeric', minute: '2-digit' })

export function timeReason(channels: string[], iso: string) {
  const hour = Number(etParts(iso).time.slice(0, 2))
  const social = channels.length > 0 && channels.every((c) => c === 'instagram' || c === 'facebook')
  if (social && hour === 12) return 'Around noon is the best time for Instagram and Facebook. The same time every weekday helps followers know when to look.'
  const aim = aims.find((a) => channels.includes(a.channel))
  return aim ? `Best time for ${channelLabel(channels).replace(' · ', ' and ')}: ${aim.best.charAt(0).toLowerCase()}${aim.best.slice(1)}.` : 'Pick a time when your followers are online.'
}

export const livePosts = (posts: SocialPost[]) => posts.filter((p) => p.status !== 'Rejected').sort((a, b) => Date.parse(a.dueAt) - Date.parse(b.dueAt))

export const storyLine = (posts: SocialPost[]) => posts.find((p) => p.story)?.story ?? null

export function weekReady(posts: SocialPost[]) {
  const drafts = posts.filter((p) => p.status === 'Draft')
  return { waiting: drafts.length, missing: drafts.filter((p) => !p.photoId).length, ready: drafts.length > 0 && drafts.every((p) => Boolean(p.photoId)) }
}

export const needsCard = (posts: SocialPost[], nowIso: string) =>
  posts.some((p) => p.status === 'Draft' && !p.picture && !p.photoId && Date.parse(p.dueAt) > Date.parse(nowIso))

export const needsPicture = (post: SocialPost) => post.status === 'Draft' && Boolean(post.picture) && !post.photoId

type Images = Parameters<typeof drawDesign>[2]

export async function renderPicture(state: DesignState, images: Images) {
  const canvas = document.createElement('canvas')
  canvas.width = designSize.width
  canvas.height = designSize.height
  const ctx = canvas.getContext('2d')
  if (!ctx) throw new Error('Could not make the picture.')
  drawDesign(ctx, state, images)
  return canvasPhoto(canvas)
}
