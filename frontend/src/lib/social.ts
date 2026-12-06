import type { PhotoConsent, SocialPost, SocialStats, SocialStatus } from '../api/social'

const zone = 'America/New_York'
const day = 86_400_000

export const channelNames: Record<string, string> = { instagram: 'Instagram', tiktok: 'TikTok', facebook: 'Facebook' }
export const channelShort: Record<string, string> = { instagram: 'IG', tiktok: 'TT', facebook: 'f' }
export const channelColour: Record<string, string> = { instagram: 'bg-[#fdeaf3] text-[#9d174d]', tiktok: 'bg-stone-900 text-white', facebook: 'bg-[#e7f0fe] text-[#1d4ed8]' }
export const channelBadge = (service: string) => ({ text: channelShort[service] ?? (service.slice(0, 2).toUpperCase() || '?'), colour: channelColour[service] ?? 'bg-brand-cream text-brand-ink' })
export const allChannels = ['instagram', 'tiktok', 'facebook']
export const photoChannels = ['instagram', 'tiktok']
export const consentLabels: Record<PhotoConsent, string> = { Product: 'Product only', ClientOk: 'Client - I have their OK' }
export const quickAsks = ['Shorter', 'Friendlier', 'Less salesy', 'Add a question', 'Stronger first line', 'Add an aftercare tip']
export const textLimits = { text: 2200 }
export const rejectReasons = ['Too salesy', 'Wrong topic', 'Not accurate', 'Too long', 'Boring']

export const statusLabel = (status: SocialStatus) =>
  ({ Draft: 'Needs your OK', Approved: 'Approved · waiting', Scheduled: 'In Buffer', Rejected: 'Rejected', Posted: 'Posted', Failed: 'Failed' })[status]

export const statsParts = (s: SocialStats) =>
  ([['Likes', s.reactions], ['Comments', s.comments], ['Shares', s.shares], ['Times seen', s.impressions], ['People reached', s.reach]] as const).map(([label, n]) => ({ label, value: n === null ? '–' : n.toLocaleString('en-US') }))

export const channelLabel = (channels: string[]) => channels.map((c) => channelNames[c] ?? c).join(' · ')

export function weekStart(iso: string) {
  const date = new Date(`${iso}T00:00:00Z`)
  const back = (date.getUTCDay() + 6) % 7
  return new Date(date.getTime() - back * day).toISOString().slice(0, 10)
}

export const shiftWeek = (iso: string, weeks: number) => new Date(new Date(`${weekStart(iso)}T00:00:00Z`).getTime() + weeks * 7 * day).toISOString().slice(0, 10)

export function weekLabel(iso: string) {
  const start = new Date(`${weekStart(iso)}T00:00:00Z`)
  const end = new Date(start.getTime() + 6 * day)
  const fmt = (d: Date, opts: Intl.DateTimeFormatOptions) => d.toLocaleDateString('en-US', { timeZone: 'UTC', ...opts })
  const sameMonth = start.getUTCMonth() === end.getUTCMonth()
  return `${fmt(start, { month: 'short', day: 'numeric' })} – ${fmt(end, sameMonth ? { day: 'numeric' } : { month: 'short', day: 'numeric' })}`
}

export const todayIso = () => new Date().toLocaleDateString('en-CA', { timeZone: zone })

export const dueLabel = (iso: string) =>
  new Date(iso).toLocaleString('en-US', { timeZone: zone, weekday: 'long', month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' })

export const postTitle = (text: string, max = 60) => {
  const line = text.split('\n').map((l) => l.trim()).find(Boolean) ?? ''
  return line.length > max ? `${line.slice(0, max - 1).trimEnd()}…` : line || 'Untitled post'
}

export const needsOk = (posts: SocialPost[]) => posts.filter((p) => p.status === 'Draft').length

export function parseLinks(links: string | null) {
  return (links ?? '').split(';').filter(Boolean).map((part) => {
    const at = part.indexOf('=')
    return { service: part.slice(0, at), url: part.slice(at + 1) }
  }).filter((l) => /^https?:\/\//.test(l.url))
}

export function etParts(iso: string) {
  const p = Object.fromEntries(new Intl.DateTimeFormat('en-CA', { timeZone: zone, year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })
    .formatToParts(new Date(iso)).map((x) => [x.type, x.value]))
  return { date: `${p.year}-${p.month}-${p.day}`, time: `${p.hour}:${p.minute}` }
}

export function etToIso(date: string, time: string) {
  const guess = Date.parse(`${date}T${time}:00Z`)
  const shown = etParts(new Date(guess).toISOString())
  return new Date(guess - (Date.parse(`${shown.date}T${shown.time}:00Z`) - guess)).toISOString()
}

export function fitSize(width: number, height: number, max = 1600) {
  const scale = Math.min(1, max / Math.max(width, height))
  return { width: Math.round(width * scale), height: Math.round(height * scale) }
}

export async function resizePhoto(file: File) {
  const image = await createImageBitmap(file)
  const { width, height } = fitSize(image.width, image.height)
  const canvas = document.createElement('canvas')
  canvas.width = width
  canvas.height = height
  canvas.getContext('2d')?.drawImage(image, 0, 0, width, height)
  return new Promise<Blob>((resolve, reject) => canvas.toBlob((b) => (b ? resolve(b) : reject(new Error('Could not read that photo.'))), 'image/jpeg', 0.85))
}

export function stepIndex(status: SocialStatus) {
  return status === 'Posted' ? 5 : status === 'Scheduled' || status === 'Approved' ? 4 : 3
}

export const perWeekOptions = [7, 5, 14]

export function approvedNote(post: Pick<SocialPost, 'status' | 'dueAt' | 'error'>) {
  if (post.status === 'Scheduled') return `In Buffer. It posts ${dueLabel(post.dueAt)}.`
  if (post.status !== 'Approved') return ''
  return post.error ? `Approved, but not in Buffer yet: ${post.error}` : 'Approved. The app keeps it and sends it to Buffer as soon as a spot opens (Buffer\'s free plan holds 10 per channel).'
}

export function weekResult(r: { approved: number; sent: number; problems: string[] }) {
  const parts = [r.approved === 0 ? 'Nothing was approved.' : `Approved ${r.approved}. ${r.sent} went to Buffer${r.approved > r.sent ? `, ${r.approved - r.sent} wait${r.approved - r.sent === 1 ? 's' : ''} in the app for a free spot` : ''}.`]
  if (r.problems.length > 0) parts.push(`Still need you: ${r.problems.join(' ')}`)
  return parts.join(' ')
}

type VersionInfo = { number: number; byOwner: boolean; instruction: string | null }
const isUndo = (v: VersionInfo) => v.instruction?.startsWith('Back to version') ?? false

export const askedSky = (v: VersionInfo) => Boolean(v.instruction) && !v.byOwner && !isUndo(v)
export const versionBy = (v: VersionInfo) => (v.byOwner || isUndo(v) ? 'You' : 'Sky')

export function versionLine(v: VersionInfo) {
  if (isUndo(v)) return `You went ${v.instruction?.toLowerCase()}. This is now version ${v.number}.`
  if (v.byOwner) return `You saved version ${v.number}.`
  return v.instruction ? `Done. Version ${v.number} is on the right.` : `Here's my first draft (version ${v.number}).`
}

export const slots = [
  { label: 'Morning', hour: 10, best: 'Instagram and Facebook on Saturday' },
  { label: 'Midday', hour: 12, best: 'Instagram and Facebook' },
  { label: 'Evening', hour: 19, best: 'TikTok' },
]

export function slotOf(iso: string) {
  const hour = Number(etParts(iso).time.slice(0, 2))
  return hour < 11 ? 0 : hour < 16 ? 1 : 2
}

export const slotIso = (dayIso: string, slot: number) => etToIso(dayIso, `${String(slots[slot].hour).padStart(2, '0')}:00`)

export const slotOpen = (dayIso: string, slot: number, now = Date.now()) => Date.parse(slotIso(dayIso, slot)) >= now + 10 * 60_000

export const weekDays = (week: string) => Array.from({ length: 7 }, (_, i) => new Date(Date.parse(`${weekStart(week)}T00:00:00Z`) + i * day).toISOString().slice(0, 10))

export type Aim = { channel: string; aim: string; best: string; min: number; max: number }

export const aims: Aim[] = [
  { channel: 'instagram', aim: '3–4 posts a week, up to one a day, each with a photo', best: 'Around noon, Sat and Sun morning', min: 3, max: 7 },
  { channel: 'tiktok', aim: '2–3 posts a week, up to one a day, each with a photo', best: 'Evening, around 7 PM', min: 2, max: 7 },
  { channel: 'facebook', aim: '3–4 posts a week, up to one a day, each with a photo', best: 'Same time as Instagram', min: 3, max: 7 },
]

export const wordCount = (text: string) => text.replace(/#\w+/g, ' ').split(/\s+/).filter((w) => /[\p{L}\p{N}]/u.test(w)).length

export function lengthNote(channels: string[], text: string) {
  const words = wordCount(text)
  const lines = text.split('\n').filter((l) => l.trim() && !/^(#\w+\s*)+$/.test(l.trim())).length
  if (channels.includes('tiktok') && (words >= 60 || lines > 4)) return `${words} words. TikTok works best as a short hook plus 1–3 lines.`
  if (channels.some((c) => c === 'instagram' || c === 'facebook') && !channels.includes('tiktok') && (words < 40 || words > 110)) return `${words} words. Aim for 40–110 on Instagram and Facebook.`
  return ''
}

export function guideStatus(planned: number, aim: Aim, held: number) {
  if (held > 0) return { text: `${held} waiting for a Buffer spot`, tone: 'ok' as const }
  if (planned < aim.min) return { text: `Add ${aim.min - planned} more`, tone: 'low' as const }
  if (planned > aim.max) return { text: 'More than needed', tone: 'low' as const }
  return { text: 'On track', tone: 'ok' as const }
}
