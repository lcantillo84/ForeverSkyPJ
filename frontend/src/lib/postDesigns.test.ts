import { describe, expect, it } from 'vitest'
import { coverRect, designById, designs, startState, wrapLines } from './postDesigns'

const measure = (s: string) => s.length * 10

describe('post designs', () => {
  it('fills the frame and crops by the chosen position', () => {
    expect(coverRect(1000, 1000, 1080, 1350)).toEqual({ x: -(1350 - 1080) / 2, y: -0, width: 1350, height: 1350 })
    expect(coverRect(2000, 1000, 1080, 1350, 1, 0, 50).x).toBe(-0)
    expect(coverRect(2000, 1000, 1080, 1350, 1, 100, 50).x).toBe(-(2700 - 1080))
    expect(coverRect(1080, 1350, 1080, 1350, 2).width).toBe(2160)
    expect(coverRect(1080, 1350, 1080, 1350, 0.5).width).toBe(1080)
  })

  it('wraps words to the width and keeps line breaks the owner typed', () => {
    expect(wrapLines('the first two of many', 100, measure)).toEqual(['the first', 'two of', 'many'])
    expect(wrapLines('Small steps\nstill count.', 1000, measure)).toEqual(['Small steps', 'still count.'])
    expect(wrapLines('averyveryverylongword', 50, measure)).toEqual(['averyveryverylongword'])
    expect(wrapLines('', 100, measure)).toEqual([''])
  })

  it('has a photo or a colour choice for every design and starts with real words', () => {
    expect(designs.map((d) => d.id)).toEqual(['photoTitle', 'photoCard', 'pov', 'poll', 'quote', 'follow'])
    for (const d of designs) {
      expect(d.photo || d.colour).toBe(true)
      for (const f of d.fields) expect(d.start[f.key]).toBeTruthy()
    }
    expect(designById('follow').start.foot).toBe('DELRAY BEACH ✦ BOCA RATON')
    expect(startState('quote')).toMatchObject({ design: 'quote', colour: 'cream', zoom: 1, x: 50, y: 50 })
  })

  it('gives each new start its own copy of the words', () => {
    const a = startState('pov')
    a.text.text = 'changed'
    expect(startState('pov').text.text).not.toBe('changed')
  })
})
