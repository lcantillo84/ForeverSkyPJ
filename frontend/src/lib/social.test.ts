import { describe, expect, it } from 'vitest'
import type { SocialPost } from '../api/social'
import { channelBadge, approvedNote, weekResult, aims, allChannels, askedSky, consentLabels, lengthNote, wordCount, statsParts, guideStatus, slotIso, slotOf, slotOpen, weekDays, channelLabel, etParts, etToIso, fitSize, needsOk, parseLinks, postTitle, shiftWeek, statusLabel, stepIndex, versionBy, versionLine, weekLabel, weekStart } from './social'

const post = (status: SocialPost['status']) => ({ status }) as SocialPost

describe('social helpers', () => {
  it('shows the real numbers and a dash for what a channel does not report', () => {
    expect(statsParts({ reactions: 0, comments: 0, shares: null, impressions: 45, reach: 31, at: '2026-12-03T15:00:00Z' })).toEqual([
      { label: 'Likes', value: '0' }, { label: 'Comments', value: '0' }, { label: 'Shares', value: '–' }, { label: 'Times seen', value: '45' }, { label: 'People reached', value: '31' },
    ])
    expect(statsParts({ reactions: 1200, comments: null, shares: null, impressions: null, reach: null, at: '' })[0].value).toBe('1,200')
  })

  it('finds the Monday of a week', () => {
    expect(weekStart('2026-11-29')).toBe('2026-11-23')
    expect(weekStart('2026-11-30')).toBe('2026-11-30')
  })

  it('moves by whole weeks', () => {
    expect(shiftWeek('2026-11-29', 1)).toBe('2026-11-30')
    expect(shiftWeek('2026-11-30', -1)).toBe('2026-11-23')
  })

  it('labels a week, also across months', () => {
    expect(weekLabel('2026-11-24')).toBe('Nov 23 – 29')
    expect(weekLabel('2026-11-30')).toBe('Nov 30 – Dec 6')
  })

  it('names statuses and channels plainly', () => {
    expect(statusLabel('Draft')).toBe('Needs your OK')
    expect(statusLabel('Approved')).toBe('Approved · waiting')
    expect(statusLabel('Scheduled')).toBe('In Buffer')
    expect(channelLabel(['tiktok', 'instagram'])).toBe('TikTok · Instagram')
    expect(allChannels).toEqual(['instagram', 'tiktok', 'facebook'])
  })

  it('counts only drafts as needing an OK', () => {
    expect(needsOk([post('Draft'), post('Scheduled'), post('Draft'), post('Rejected')])).toBe(2)
  })

  it('reads saved links and drops unsafe ones', () => {
    expect(parseLinks('tiktok=https://x.test/a;facebook=javascript:alert(1)')).toEqual([{ service: 'tiktok', url: 'https://x.test/a' }])
    expect(parseLinks(null)).toEqual([])
  })

  it("turns the studio's Eastern day and time into UTC and back, in and out of daylight time", () => {
    expect(etToIso('2026-12-02', '12:00')).toBe('2026-12-02T17:00:00.000Z')
    expect(etToIso('2026-07-01', '09:30')).toBe('2026-07-01T13:30:00.000Z')
    expect(etParts('2026-12-02T17:00:00Z')).toEqual({ date: '2026-12-02', time: '12:00' })
  })

  it('shrinks a photo to fit 1600px and never enlarges', () => {
    expect(fitSize(4000, 3000)).toEqual({ width: 1600, height: 1200 })
    expect(fitSize(1200, 3200)).toEqual({ width: 600, height: 1600 })
    expect(fitSize(800, 600)).toEqual({ width: 800, height: 600 })
  })

  it('places the post on the stepper', () => {
    expect(stepIndex('Draft')).toBe(3)
    expect(stepIndex('Scheduled')).toBe(4)
    expect(stepIndex('Approved')).toBe(4)
    expect(stepIndex('Posted')).toBe(5)
  })

  it('describes each version plainly', () => {
    expect(versionLine({ number: 1, byOwner: false, instruction: null })).toBe("Here's my first draft (version 1).")
    expect(versionLine({ number: 3, byOwner: false, instruction: 'Shorter' })).toBe('Done. Version 3 is on the right.')
    expect(versionLine({ number: 4, byOwner: true, instruction: null })).toBe('You saved version 4.')
    expect(versionLine({ number: 5, byOwner: true, instruction: 'Back to version 3' })).toBe('You went back to version 3. This is now version 5.')
  })

  it('shows an undo of a Sky version once, as yours, not as a message to Sky', () => {
    const undo = { number: 3, byOwner: false, instruction: 'Back to version 1' }
    expect(askedSky(undo)).toBe(false)
    expect(versionBy(undo)).toBe('You')
    expect(askedSky({ number: 2, byOwner: false, instruction: 'Shorter' })).toBe(true)
    expect(versionBy({ number: 2, byOwner: false, instruction: 'Shorter' })).toBe('Sky')
  })

  it('puts a post in the morning, midday or evening row by Eastern hour', () => {
    expect(slotOf('2026-12-01T15:00:00Z')).toBe(0)
    expect(slotOf('2026-12-01T15:59:00Z')).toBe(0)
    expect(slotOf('2026-12-01T16:00:00Z')).toBe(1)
    expect(slotOf('2026-12-01T20:59:00Z')).toBe(1)
    expect(slotOf('2026-12-01T21:00:00Z')).toBe(2)
    expect(slotOf('2026-12-03T00:00:00Z')).toBe(2)
    expect(slotOf('2026-07-01T14:30:00Z')).toBe(0)
  })

  it('turns a day and row into the Eastern posting time', () => {
    expect(slotIso('2026-12-01', 0)).toBe('2026-12-01T15:00:00.000Z')
    expect(slotIso('2026-12-02', 1)).toBe('2026-12-02T17:00:00.000Z')
    expect(slotIso('2026-07-01', 2)).toBe('2026-07-01T23:00:00.000Z')
  })

  it('closes spots that are past or less than 10 minutes away', () => {
    const now = Date.parse('2026-12-03T16:51:00Z')
    expect(slotOpen('2026-12-03', 0, now)).toBe(false)
    expect(slotOpen('2026-12-03', 1, now)).toBe(false)
    expect(slotOpen('2026-12-03', 2, now)).toBe(true)
    expect(slotOpen('2026-12-02', 2, now)).toBe(false)
    expect(slotOpen('2026-12-03', 1, Date.parse('2026-12-03T16:50:00Z'))).toBe(true)
  })

  it('lists the 7 days of a week from Monday', () => {
    expect(weekDays('2026-12-03')).toEqual(['2026-11-30', '2026-12-01', '2026-12-02', '2026-12-03', '2026-12-04', '2026-12-05', '2026-12-06'])
  })

  it('tells the owner whether a channel is on track', () => {
    const [instagram] = aims
    expect(aims.map((a) => a.channel)).toEqual(['instagram', 'tiktok', 'facebook'])
    expect(guideStatus(0, instagram, 0)).toEqual({ text: 'Add 3 more', tone: 'low' })
    expect(guideStatus(3, instagram, 0)).toEqual({ text: 'On track', tone: 'ok' })
    expect(guideStatus(8, instagram, 0)).toEqual({ text: 'More than needed', tone: 'low' })
    expect(guideStatus(7, instagram, 0)).toEqual({ text: 'On track', tone: 'ok' })
    expect(guideStatus(3, instagram, 2)).toEqual({ text: '2 waiting for a Buffer spot', tone: 'ok' })
  })

  it('counts words without hashtags or emoji', () => {
    expect(wordCount('New chain day! ✨ Come see it.\n\n#permanentjewelry #delraybeach')).toBe(6)
  })

  it('nudges Instagram and Facebook toward 40 to 110 words', () => {
    const words = (n: number) => Array.from({ length: n }, () => 'chain').join(' ')
    expect(lengthNote(['instagram', 'facebook'], words(20))).toBe('20 words. Aim for 40–110 on Instagram and Facebook.')
    expect(lengthNote(['instagram', 'facebook'], words(60))).toBe('')
    expect(lengthNote(['facebook'], words(130))).toBe('130 words. Aim for 40–110 on Instagram and Facebook.')
  })

  it('nudges TikTok toward a hook plus 1 to 3 lines', () => {
    expect(lengthNote(['tiktok'], 'Your wrist, but forever.\nPick a chain.\nWe weld it on.\n\n#permanentjewelry #delraybeach')).toBe('')
    expect(lengthNote(['tiktok'], 'Hook\none\ntwo\nthree\nfour')).toBe('5 words. TikTok works best as a short hook plus 1–3 lines.')
  })

  it('offers exactly the two photo choices', () => {
    expect(Object.values(consentLabels)).toEqual(['Product only', 'Client - I have their OK'])
  })

  it('explains where an approved post is', () => {
    expect(approvedNote({ status: 'Approved', dueAt: '2026-12-08T17:00:00Z', error: null })).toMatch(/^Approved\. The app keeps it/)
    expect(approvedNote({ status: 'Approved', dueAt: '2026-12-08T17:00:00Z', error: 'Photo posts work once the site is live.' })).toBe('Approved, but not in Buffer yet: Photo posts work once the site is live.')
    expect(approvedNote({ status: 'Scheduled', dueAt: '2026-12-08T17:00:00Z', error: null })).toBe('In Buffer. It posts Tuesday, Dec 8, 12:00 PM.')
    expect(approvedNote({ status: 'Draft', dueAt: '2026-12-08T17:00:00Z', error: null })).toBe('')
  })

  it('sums up an approved week', () => {
    expect(weekResult({ approved: 3, sent: 2, problems: ['Fri Dec 4: Add a photo first. Every post needs one.'] }))
      .toBe('Approved 3. 2 went to Buffer, 1 waits in the app for a free spot. Still need you: Fri Dec 4: Add a photo first. Every post needs one.')
    expect(weekResult({ approved: 0, sent: 0, problems: [] })).toBe('Nothing was approved.')
  })

  it('shows its own badge for each Buffer account, because the live page blocks pictures from Instagram, TikTok and Facebook', () => {
    expect(channelBadge('instagram')).toEqual({ text: 'IG', colour: 'bg-[#fdeaf3] text-[#9d174d]' })
    expect(channelBadge('tiktok').text).toBe('TT')
    expect(channelBadge('facebook').text).toBe('f')
    expect(channelBadge('pinterest')).toEqual({ text: 'PI', colour: 'bg-brand-cream text-brand-ink' })
    expect(channelBadge('').text).toBe('?')
  })
})

describe('postTitle', () => {
  it('uses the first non-empty line of the post', () => {
    expect(postTitle('\n  Week one, done! ✦\n\nMore text #permanentjewelry')).toBe('Week one, done! ✦')
  })

  it('shortens long first lines', () => {
    expect(postTitle('Why am I doing this? A mom on a break from tech tries permanent jewelry', 30)).toBe('Why am I doing this? A mom on…')
  })

  it('names empty posts', () => {
    expect(postTitle('   ')).toBe('Untitled post')
  })
})
