import { http } from '../lib/http'

export type SocialStatus = 'Draft' | 'Approved' | 'Scheduled' | 'Rejected' | 'Posted' | 'Failed'
export type PhotoConsent = 'Product' | 'ClientOk'

export interface SocialChannel {
  id: string
  name: string
  displayName: string
  service: string
  avatar: string
  disconnected: boolean
  paused: boolean
}

export interface SocialChannels {
  configured: boolean
  channels: SocialChannel[]
  waiting: Record<string, number>
  held: Record<string, number>
}

export interface SocialPost {
  id: string
  dueAt: string
  channels: string[]
  status: SocialStatus
  photoIdea: string
  photoId: string | null
  text: string
  version: number
  byOwner: boolean
  rejectReason: string | null
  links: string | null
  error: string | null
  stats: SocialStats | null
  story?: string | null
  beat?: string | null
  picture?: SocialPicture | null
}

export interface SocialPicture {
  design: string
  photo: string
  kicker: string
  title: string
  accent: string
  body: string
  colour?: string | null
}

export interface SocialStats {
  reactions: number | null
  comments: number | null
  shares: number | null
  impressions: number | null
  reach: number | null
  at: string
}

export interface SocialPosted {
  posts: SocialPost[]
  bestId: string | null
}

export interface SocialIdea {
  id: string
  text: string
  fromSky: boolean
  createdAt: string
  usedAt: string | null
}

export interface SocialVersion {
  number: number
  text: string
  byOwner: boolean
  instruction: string | null
  createdAt: string
}

export interface SocialCheck {
  kind: 'OK' | 'Fix' | 'Fill'
  text: string
}

export interface SocialPostDetail {
  post: SocialPost
  versions: SocialVersion[]
  check: SocialCheck[]
  photoConsent: PhotoConsent | null
}

export interface ApproveWeekResult {
  approved: number
  sent: number
  problems: string[]
}

export interface OwnPostInput {
  text: string
  dueAt: string
  channels: string[]
  photoIdea: string
}

export const socialKeys = {
  all: ['social'] as const,
  channels: () => [...socialKeys.all, 'channels'] as const,
  week: (week: string) => [...socialKeys.all, 'week', week] as const,
  ideas: () => [...socialKeys.all, 'ideas'] as const,
  posted: () => [...socialKeys.all, 'posted'] as const,
  drafts: () => [...socialKeys.all, 'drafts'] as const,
  post: (id: string) => [...socialKeys.all, 'post', id] as const,
  library: () => [...socialKeys.all, 'library'] as const,
}

const post = <T>(path: string, body?: unknown) => http<T>(`/api/social/${path}`, { method: 'POST', body: body === undefined ? undefined : JSON.stringify(body) })

export const fetchChannels = () => http<SocialChannels>('/api/social/channels')
export const fetchWeek = (week: string) => http<SocialPost[]>(`/api/social/posts?week=${week}`)
export const fetchIdeas = () => http<SocialIdea[]>('/api/social/ideas')
export const fetchDrafts = () => http<SocialPost[]>('/api/social/posts/drafts')
export const fetchPosted = () => http<SocialPosted>('/api/social/posted')
export const planWeek = ({ week, count, story }: { week: string; count: number; story?: boolean }) => post<SocialPost[]>('posts/plan', story ? { week, count, story } : { week, count })
export const fillPictures = (week: string) => post<SocialPost[]>('posts/pictures', { week })
export const approveWeek = (week: string) => post<ApproveWeekResult>('posts/approve-week', { week })
export const createOwnPost = (input: OwnPostInput) => post<SocialPost>('posts', input)
export const addIdea = (text: string) => post<SocialIdea>('ideas', { text })
export const deleteIdea = (id: string) => http<void>(`/api/social/ideas/${id}`, { method: 'DELETE' })
export const suggestIdeas = () => post<SocialIdea[]>('ideas/suggest')
export const ideaToPost = (id: string) => post<SocialPost>(`ideas/${id}/post`)
export const movePost = ({ id, dueAt }: { id: string; dueAt: string }) => post<SocialPost>(`posts/${id}/move`, { dueAt })
export const approvePost = (id: string) => post<SocialPost>(`posts/${id}/approve`)
export const cancelPost = (id: string) => post<SocialPost>(`posts/${id}/cancel`)
export const rejectPost = ({ id, reason }: { id: string; reason: string }) => post<SocialPost>(`posts/${id}/reject`, { reason })
export const fetchPost = (id: string) => http<SocialPostDetail>(`/api/social/posts/${id}`)
export const revisePost = ({ id, instruction }: { id: string; instruction: string }) => post<SocialPost>(`posts/${id}/revise`, { instruction })
export const saveVersion = ({ id, text }: { id: string; text: string }) => post<SocialPost>(`posts/${id}/versions`, { text })
export const undoVersion = (id: string) => post<SocialPost>(`posts/${id}/undo`)
export const schedulePost = ({ id, dueAt, channels }: { id: string; dueAt: string; channels: string[] }) =>
  http<SocialPost>(`/api/social/posts/${id}/schedule`, { method: 'PUT', body: JSON.stringify({ dueAt, channels }) })
export const uploadPhoto = ({ id, photo, consent }: { id: string; photo: Blob; consent: PhotoConsent }) => {
  const body = new FormData()
  body.append('file', photo, photo.type === 'image/png' ? 'photo.png' : 'photo.jpg')
  body.append('consent', consent)
  return http<{ photoId: string; consent: PhotoConsent }>(`/api/social/posts/${id}/photo`, { method: 'POST', body })
}
export const photoUrl = (id: string) => `/api/social/photos/${id}`

export interface LibraryPhoto { id: string; name: string; note: string; consent: PhotoConsent; createdAt: string }
export const fetchLibrary = () => http<LibraryPhoto[]>('/api/social/library')
export const addLibraryPhoto = ({ photo, consent, note }: { photo: Blob; consent: PhotoConsent; note: string }) => {
  const body = new FormData()
  body.append('file', photo, 'photo.jpg')
  body.append('consent', consent)
  body.append('note', note)
  return http<LibraryPhoto>('/api/social/library', { method: 'POST', body })
}
export const libraryImageUrl = (id: string) => `/api/social/library/${id}/image`
