import { describe, expect, it } from 'vitest'
import { fileName } from './pictures'
import { coverRect, designById, designs, photoPath, readyPosts, startState, sunstonePhotos, wrapLines } from './postDesigns'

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

  it('ships the 11 ready posts from the first post maker, each with its Sunstone photo in the app', () => {
    expect(readyPosts.map((p) => p.name)).toEqual(['The first two of many', 'What is permanent jewelry?', 'No clasp', 'Does it hurt?', 'Can it come off?', 'Follow my journey', 'Silver, rose or gold?', 'POV: my welder', 'Small steps', 'Meant to be forever', 'Trying anyway'])
    for (const post of readyPosts) {
      const design = designById(post.state.design)
      expect(design.photo ? post.photo : null).toBe(post.photo)
      if (post.photo) expect(sunstonePhotos).toContain(post.photo)
      for (const f of design.fields) expect(post.state.text[f.key]).toBeTruthy()
    }
    const shipped = Object.keys(import.meta.glob('/public/post-photos/*.jpg'))
    for (const name of sunstonePhotos) expect(shipped).toContain(`/public${photoPath(name)}`)
    expect(readyPosts[5].state).toMatchObject({ design: 'follow', colour: 'white' })
  })

  it('names downloads after the post', () => {
    expect(fileName('Silver, rose or gold?')).toBe('forever-sky-silver-rose-or-gold.jpg')
    expect(fileName('!!!')).toBe('forever-sky-picture.jpg')
  })
})
