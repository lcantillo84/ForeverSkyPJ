import { describe, expect, it } from 'vitest'
import type { SocialPicture, SocialPost } from '../api/social'
import { consentFor, dayLabel, dayShort, defaultWeek, livePosts, needsCard, needsPicture, ownPhotoState, pictureState, storyLine, swapPhoto, timeLabel, timeReason, weekReady, workWeekLabel } from './planWeek'
import { designById } from './postDesigns'

const pic = (design: string, more: Partial<SocialPicture> = {}): SocialPicture => ({ design, photo: 'snip', kicker: 'Week two', title: 'Back at it', accent: 'practice makes forever', body: 'A tiny weld', ...more })

const post = (more: Partial<SocialPost> = {}): SocialPost => ({
  id: 'p1', dueAt: '2026-12-14T17:00:00Z', channels: ['instagram', 'facebook'], status: 'Draft', photoIdea: '', photoId: null, text: 'Hi',
  version: 1, byOwner: false, rejectReason: null, links: null, error: null, stats: null, ...more,
})

describe('pictureState', () => {
  it('puts each design’s words in the fields the picture maker draws', () => {
    expect(pictureState(pic('photoTitle')).text).toEqual({ kicker: 'Week two', title: 'Back at it', accent: 'practice makes forever' })
    expect(pictureState(pic('photoCard')).text).toEqual({ title: 'Back at it', accent: 'practice makes forever', body: 'A tiny weld' })
    expect(pictureState(pic('pov')).text).toEqual({ text: 'A tiny weld' })
    expect(pictureState(pic('poll', { title: 'Silver or gold?', body: 'Tell me below ↓' })).text).toEqual({ title: 'Silver or gold?', sub: 'Tell me below ↓' })
    expect(pictureState(pic('quote')).text).toEqual({ quote: 'A tiny weld', sub: 'Week two' })
    expect(pictureState(pic('follow')).text).toEqual({ title: 'Back at it', accent: 'practice makes forever', body: 'A tiny weld', foot: designById('follow').start.foot })
  })

  it('keeps the picture maker’s look and never shows its sample words', () => {
    const state = pictureState(pic('photoCard', { accent: '', body: '' }))
    expect(state).toMatchObject({ design: 'photoCard', colour: 'cream', zoom: 1, x: 50, y: 50 })
    expect(state.text).toEqual({ title: 'Back at it', accent: '', body: '' })
  })

  it('falls back to a photo card for a design it does not know', () => {
    expect(pictureState(pic('collage')).design).toBe('photoCard')
  })

  it('uses the title when Sky left the main words empty', () => {
    expect(pictureState(pic('pov', { body: '' })).text).toEqual({ text: 'Back at it' })
    expect(pictureState(pic('quote', { body: '', kicker: '' })).text).toEqual({ quote: 'Back at it', sub: designById('quote').start.sub })
  })
})

describe('word cards', () => {
  it('draws a word card in the colour the server picked, and cream when it is unknown', () => {
    const card = { design: 'quote', photo: '', kicker: 'DELRAY BEACH ✦ BOCA RATON', title: '', accent: '', body: 'Saturday, and a fresh week of learning ahead.' }
    expect(pictureState({ ...card, colour: 'sage' })).toMatchObject({ design: 'quote', colour: 'sage', text: { quote: card.body, sub: card.kicker } })
    expect(pictureState({ ...card, colour: 'toString' }).colour).toBe('cream')
    expect(pictureState(card).colour).toBe('cream')
  })

  it('asks the server for word cards only when a future draft has no picture and no photo', () => {
    const now = '2026-12-07T16:00:00Z'
    expect(needsCard([post({ dueAt: '2026-12-10T17:00:00Z' })], now)).toBe(true)
    expect(needsCard([post({ dueAt: '2026-12-06T15:00:00Z' })], now)).toBe(false)
    expect(needsCard([post({ photoId: 'x' }), post({ picture: pic('quote') }), post({ status: 'Scheduled' })], now)).toBe(false)
  })
})

describe('swapPhoto', () => {
  it('keeps the words and design and changes only the photo', () => {
    expect(swapPhoto(pic('photoTitle'), 'my-kit')).toEqual(pic('photoTitle', { photo: 'my-kit' }))
  })

  it('moves a design without a photo to a photo card', () => {
    expect(swapPhoto(pic('quote'), 'my-kit')).toMatchObject({ design: 'photoCard', photo: 'my-kit', body: 'A tiny weld' })
  })

  it('makes a photo-only picture for a post that had none', () => {
    expect(swapPhoto(null, 'snip')).toEqual({ design: 'photoTitle', photo: 'snip', kicker: '', title: '', accent: '', body: '' })
  })
})

describe('ownPhotoState', () => {
  it('keeps the words and design for the owner’s own photo', () => {
    expect(ownPhotoState(pic('photoTitle'))).toEqual(pictureState(pic('photoTitle')))
  })

  it('moves a design without a photo to a photo card so her photo shows', () => {
    expect(ownPhotoState(pic('follow'))).toMatchObject({ design: 'photoCard', text: { title: 'Back at it', accent: 'practice makes forever', body: 'A tiny weld' } })
  })

  it('shows only her photo on a post Sky planned without a picture', () => {
    expect(ownPhotoState(null)).toMatchObject({ design: 'photoTitle', text: { kicker: '', title: '', accent: '' }, zoom: 1, x: 50, y: 50 })
  })
})

describe('consentFor', () => {
  const library = [
    { id: 'a', name: 'lib:a', note: 'my bracelet', consent: 'Product' as const, createdAt: '2026-12-07T00:00:00Z' },
    { id: 'b', name: 'lib:b', note: 'client anklet', consent: 'ClientOk' as const, createdAt: '2026-12-07T00:00:00Z' },
  ]

  it('uploads a photo from My photos with the consent she gave it', () => {
    expect(consentFor('lib:b', library)).toBe('ClientOk')
    expect(consentFor('lib:a', library)).toBe('Product')
  })

  it('treats the Sunstone photos and unknown names as product photos', () => {
    expect(consentFor('snip', library)).toBe('Product')
    expect(consentFor('lib:gone', undefined)).toBe('Product')
  })
})

describe('week labels', () => {
  it('opens next week on a weekend and this week on a weekday', () => {
    expect(defaultWeek('2026-12-06')).toBe('2026-12-07')
    expect(defaultWeek('2026-12-12')).toBe('2026-12-14')
    expect(defaultWeek('2026-12-09')).toBe('2026-12-07')
  })

  it('shows Monday to Friday', () => {
    expect(workWeekLabel('2026-12-16')).toBe('Dec 14 – 18')
    expect(workWeekLabel('2026-12-30')).toBe('Dec 28 – Jan 1')
  })

  it('shows the day and time in Florida time', () => {
    expect(dayShort('2026-12-14T17:00:00Z')).toBe('Mon')
    expect(dayLabel('2026-12-14T17:00:00Z')).toBe('Mon · Dec 14')
    expect(timeLabel('2026-12-14T17:00:00Z')).toBe('12:00 PM')
  })
})

describe('timeReason', () => {
  it('explains the noon story time and other times from the posting aims', () => {
    expect(timeReason(['instagram', 'facebook'], '2026-12-14T17:00:00Z')).toMatch(/^Around noon is the best time for Instagram and Facebook/)
    expect(timeReason(['instagram', 'facebook'], '2026-12-15T00:00:00Z')).toBe('Best time for Instagram and Facebook: around noon, Sat and Sun morning.')
    expect(timeReason(['tiktok'], '2026-12-15T00:00:00Z')).toBe('Best time for TikTok: evening, around 7 PM.')
  })
})

describe('week state', () => {
  it('drops rejected posts and sorts by time', () => {
    const list = livePosts([post({ id: 'b', dueAt: '2026-12-15T17:00:00Z' }), post({ id: 'x', status: 'Rejected' }), post({ id: 'a' })])
    expect(list.map((p) => p.id)).toEqual(['a', 'b'])
  })

  it('reads the story from any post that has one, and none for old weeks', () => {
    expect(storyLine([post(), post({ story: 'Getting ready for my first clients' })])).toBe('Getting ready for my first clients')
    expect(storyLine([post()])).toBeNull()
  })

  it('lets the week be approved only when every draft has its picture', () => {
    expect(weekReady([post({ photoId: 'x' }), post({ photoId: null })])).toEqual({ waiting: 2, missing: 1, ready: false })
    expect(weekReady([post({ photoId: 'x' }), post({ status: 'Scheduled' })])).toEqual({ waiting: 1, missing: 0, ready: true })
    expect(weekReady([post({ status: 'Approved', photoId: 'x' })]).ready).toBe(false)
  })

  it('attaches a picture only to drafts that have one planned and no photo yet', () => {
    expect(needsPicture(post({ picture: pic('photoTitle') }))).toBe(true)
    expect(needsPicture(post({ picture: pic('photoTitle'), photoId: 'x' }))).toBe(false)
    expect(needsPicture(post({ picture: pic('photoTitle'), status: 'Approved' }))).toBe(false)
    expect(needsPicture(post())).toBe(false)
  })
})
