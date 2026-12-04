import { describe, expect, it } from 'vitest'
import type { SocialPost } from '../api/social'
import { aims, askedElla, statsParts, guideStatus, slotIso, slotOf, slotOpen, weekDays, channelLabel, etParts, etToIso, fitSize, needsOk, parseLinks, shiftWeek, statusLabel, stepIndex, versionBy, versionLine, weekLabel, weekStart } from './social'

const post = (status: SocialPost['status']) => ({ status }) as SocialPost

describe('social helpers', () => {
  it('shows the real LinkedIn numbers and a dash for what LinkedIn does not report', () => {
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
    expect(channelLabel(['linkedin', 'instagram'])).toBe('LinkedIn · Instagram')
  })

  it('counts only drafts as needing an OK', () => {
    expect(needsOk([post('Draft'), post('Scheduled'), post('Draft'), post('Rejected')])).toBe(2)
  })

  it('reads saved links and drops unsafe ones', () => {
    expect(parseLinks('linkedin=https://x.test/a;facebook=javascript:alert(1)')).toEqual([{ service: 'linkedin', url: 'https://x.test/a' }])
    expect(parseLinks(null)).toEqual([])
  })

  it('turns Tim local day and time into UTC and back, in and out of daylight time', () => {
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
    expect(stepIndex('Posted')).toBe(5)
  })

  it('describes each version plainly', () => {
    expect(versionLine({ number: 1, byOwner: false, instruction: null })).toBe("Here's my first draft (version 1).")
    expect(versionLine({ number: 3, byOwner: false, instruction: 'Shorter' })).toBe('Done. Version 3 is on the right.')
    expect(versionLine({ number: 4, byOwner: true, instruction: null })).toBe('You saved version 4.')
    expect(versionLine({ number: 5, byOwner: true, instruction: 'Back to version 3' })).toBe('You went back to version 3. This is now version 5.')
  })

  it('shows an undo of an Ella version once, as yours, not as a message to Ella', () => {
    const undo = { number: 3, byOwner: false, instruction: 'Back to version 1' }
    expect(askedElla(undo)).toBe(false)
    expect(versionBy(undo)).toBe('You')
    expect(askedElla({ number: 2, byOwner: false, instruction: 'Shorter' })).toBe(true)
    expect(versionBy({ number: 2, byOwner: false, instruction: 'Shorter' })).toBe('Ella')
  })

  it('puts a post in the morning, midday or afternoon row by Tim local hour', () => {
    expect(slotOf('2026-12-01T15:00:00Z')).toBe(0)
    expect(slotOf('2026-12-01T15:59:00Z')).toBe(0)
    expect(slotOf('2026-12-01T16:00:00Z')).toBe(1)
    expect(slotOf('2026-12-01T18:59:00Z')).toBe(1)
    expect(slotOf('2026-12-01T19:00:00Z')).toBe(2)
    expect(slotOf('2026-07-01T14:30:00Z')).toBe(0)
  })

  it('turns a day and row into the Eastern posting time', () => {
    expect(slotIso('2026-12-01', 0)).toBe('2026-12-01T15:00:00.000Z')
    expect(slotIso('2026-12-02', 1)).toBe('2026-12-02T17:00:00.000Z')
    expect(slotIso('2026-07-01', 2)).toBe('2026-07-01T20:00:00.000Z')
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

  it('tells Tim whether a channel is on track', () => {
    const [linkedIn] = aims
    expect(guideStatus(0, linkedIn, 0)).toEqual({ text: 'Add 2 more', tone: 'low' })
    expect(guideStatus(2, linkedIn, 2)).toEqual({ text: 'On track', tone: 'ok' })
    expect(guideStatus(6, linkedIn, 2)).toEqual({ text: 'More than needed', tone: 'low' })
    expect(guideStatus(3, linkedIn, 8)).toEqual({ text: 'Buffer almost full', tone: 'warn' })
  })
})
